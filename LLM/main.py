import os
import json
import asyncio
import torch
import logging
import requests
from enum import Enum
from typing import Callable, List, Optional
from pydantic import BaseModel
from schemas import Query, QueryResponse
from qdrant_client import QdrantClient
from fastapi import FastAPI, HTTPException
from fastapi.responses import JSONResponse
from transformers import AutoTokenizer, AutoModel, AutoModelForSeq2SeqLM
from urllib3.exceptions import InsecureRequestWarning
from prometheus_fastapi_instrumentator import Instrumentator

from tenancy import owner_filter
from answering import (
    ANSWER_MODEL,
    answer_with_ollama,
    approximate_tokens,
    ollama_enabled,
    prompt_token_budget,
    rows_for_question,
)
from analytics import (
    answer_with_pandas,
    raw_rows,
    find_matching_rows,
    load_document_dataframe,
    rows_payload,
)

# Set cache directory for transformers models
os.environ['TRANSFORMERS_CACHE'] = '/app/model_cache'
os.environ['HF_HOME'] = '/app/model_cache'
# Explicitly set HuggingFace endpoint to avoid proxy/mirror issues
os.environ['HF_ENDPOINT'] = 'https://huggingface.co'
# Clear any proxy settings that might interfere
for proxy_var in ['HTTP_PROXY', 'HTTPS_PROXY', 'http_proxy', 'https_proxy']:
    if proxy_var in os.environ:
        del os.environ[proxy_var]

# Disable SSL warnings
requests.packages.urllib3.disable_warnings(InsecureRequestWarning)

class EnvironmentVariables(str, Enum):
    QDRANT_HOST = "QDRANT_HOST"
    QDRANT_PORT = "QDRANT_PORT"
    QDRANT_API_KEY = "QDRANT_API_KEY"
    EMBEDDING_MODEL = "EMBEDDING_MODEL"
    QDRANT_USE_HTTPS = "QDRANT_USE_HTTPS"
    TEXT_GENERATION_MODEL = "TEXT_GENERATION_MODEL"

class ComputeEmbedding(BaseModel):
    text: str

class ComputeBatchEmbeddings(BaseModel):
    texts: list[str]

DOCUMENT_COLLECTION = "documents"
SUMMARY_COLLECTION = "summaries"

default_qdrant_port = 6333
default_qdrant_host = "localhost"
# Instruction-tuned so it answers questions rather than summarizing them.
default_text_generation_model = "google/flan-t5-large"
default_embedding_model = "sentence-transformers/all-MiniLM-L6-v2"

QDRANT_HOST = os.getenv(EnvironmentVariables.QDRANT_HOST.value, default_qdrant_host)
QDRANT_PORT = int(os.getenv(EnvironmentVariables.QDRANT_PORT.value, default_qdrant_port))
QDRANT_USE_HTTPS = os.getenv(EnvironmentVariables.QDRANT_USE_HTTPS.value, "false").lower() == "true"
EMBEDDING_MODEL = os.getenv(EnvironmentVariables.EMBEDDING_MODEL.value, default_embedding_model)
TEXT_GENERATION_MODEL = os.getenv(EnvironmentVariables.TEXT_GENERATION_MODEL.value, default_text_generation_model)
QDRANT_API_KEY = os.getenv(EnvironmentVariables.QDRANT_API_KEY.value, None)

app = FastAPI()
logging.basicConfig(level=logging.INFO)
logger = logging.getLogger(__name__)
tokenizer = AutoTokenizer.from_pretrained(EMBEDDING_MODEL)
embedding_model = AutoModel.from_pretrained(EMBEDDING_MODEL)
# With ANSWER_MODEL set, answers come from Ollama and flan-t5 is never downloaded.
class Seq2SeqAnswerer:
    """The local fallback answer model (flan-t5 and similar).

    transformers 5 removed the text2text-generation pipeline, so this loads the
    model directly; it is called the same way the pipeline was.
    """

    def __init__(self, model_name: str):
        self.tokenizer = AutoTokenizer.from_pretrained(model_name)
        self.model = AutoModelForSeq2SeqLM.from_pretrained(model_name)
        self.model.eval()

    def __call__(self, prompt: str, max_new_tokens: int = 200, do_sample: bool = False, truncation: bool = True):
        inputs = self.tokenizer(prompt, return_tensors="pt", truncation=truncation)
        with torch.no_grad():
            output = self.model.generate(**inputs, max_new_tokens=max_new_tokens, do_sample=do_sample)
        return [{"generated_text": self.tokenizer.decode(output[0], skip_special_tokens=True)}]


model = None if ollama_enabled() else Seq2SeqAnswerer(TEXT_GENERATION_MODEL)
logging.getLogger(__name__).info(
    "Answering with %s", f"Ollama model {ANSWER_MODEL}" if ollama_enabled() else TEXT_GENERATION_MODEL
)

# Use http:// explicitly if QDRANT_USE_HTTPS is False
qdrant_url = f"{'https' if QDRANT_USE_HTTPS else 'http'}://{QDRANT_HOST}:{QDRANT_PORT}"
qdrant_client = QdrantClient(url=qdrant_url, api_key=QDRANT_API_KEY, prefer_grpc=False)

# Instrument the FastAPI app for Prometheus metrics
Instrumentator().instrument(app).expose(app)

@app.get("/health", response_model=dict)
async def health():
    # Models are loaded once at startup; re-loading them here would make every
    # health check take minutes.
    if tokenizer is None or embedding_model is None or (model is None and not ollama_enabled()):
        raise HTTPException(status_code=500, detail="Models failed to load at startup")
    return {"status": "ok"}

def format_row(index: int, row: dict, columns: Optional[List[str]] = None) -> str:
    keys = [c for c in columns if c in row] if columns else list(row.keys())
    fields = " | ".join(
        f"{key}: {row[key]}" for key in keys
        if key != "embedding" and row.get(key) is not None and str(row.get(key)).strip()
    )
    return f"Row {index}: {fields}"


def build_prompt(
    question: str,
    rows: List[dict],
    columns: Optional[List[str]] = None,
    count_tokens: Optional[Callable[[str], int]] = None,
    max_tokens: Optional[int] = None,
) -> str:
    """Render retrieved rows as a readable table so the model can reason over them.

    The model only reads its first max_tokens tokens and cuts the rest. If the
    rows ran past that limit, the question at the end was cut off and the model
    just repeated the rows back. So the question comes first, and rows are
    added only while the whole prompt still fits.
    """
    header = (
        f"Question: {question}\n"
        "Answer the question using only the spreadsheet rows below. "
        "If the rows do not contain the answer, say you do not have enough information.\n\n"
        "Rows:\n"
    )
    footer = f"\n\nQuestion: {question}\nAnswer:"

    lines: List[str] = []
    for index, row in enumerate(rows, start=1):
        candidate = lines + [format_row(index, row, columns)]
        prompt = header + "\n".join(candidate) + footer
        if lines and count_tokens and max_tokens and count_tokens(prompt) > max_tokens:
            break
        lines = candidate
    return header + "\n".join(lines) + footer


def count_model_tokens(text: str) -> int:
    return len(model.tokenizer(text, truncation=False)["input_ids"])


def model_max_tokens() -> int:
    limit = getattr(model.tokenizer, "model_max_length", 512)
    # Some tokenizers report a huge sentinel when no limit is configured.
    return limit if limit and limit < 100_000 else 512


@app.post("/query", response_model=QueryResponse)
async def process_query(query: Query) -> QueryResponse:
    try:
        # Aggregate questions need every row, not the ten most similar ones, so
        # try to compute an exact answer before falling back to retrieval.
        frame = load_document_dataframe(
            qdrant_client, DOCUMENT_COLLECTION, query.user_id, query.document_id, SUMMARY_COLLECTION
        )
        if frame.empty:
            # Same answer for another user's document as for a missing one.
            raise HTTPException(status_code=404, detail="Document not found")

        computed = answer_with_pandas(query.question, frame)
        if computed is not None:
            logger.info("Answered from computed statistics for %s", query.document_id)
            return QueryResponse(
                answer=computed.answer,
                question=query.question,
                document_id=query.document_id,
                relevantRows=computed.rows,
                columns=list(frame.columns)
            )

        matched = find_matching_rows(query.question, frame)
        if matched is not None:
            relevant_rows = rows_payload(matched)
            logger.info("Matched %d rows exactly for %s", len(relevant_rows), query.document_id)
        else:
            inputs = tokenizer(query.question, return_tensors="pt", truncation=True, padding=True)
            with torch.no_grad():
                question_embedding = embedding_model(**inputs).last_hidden_state.mean(dim=1).numpy().tolist()[0]
            search_result = qdrant_client.query_points(
                collection_name=DOCUMENT_COLLECTION,
                query=question_embedding,
                query_filter=owner_filter(query.user_id, query.document_id),
                limit=10
            ).points
            relevant_rows = [json.loads(hit.payload["content"]) for hit in search_result]
            logger.info(f"Retrieved {len(relevant_rows)} rows for {query.document_id}")

        if not relevant_rows:
            return QueryResponse(
                answer="No matching rows were found for this question.",
                question=query.question,
                document_id=query.document_id,
                relevantRows=[],
                columns=list(frame.columns)
            )

        if ollama_enabled():
            columns = list(frame.columns)
            budget = prompt_token_budget()
            prompt_rows = rows_for_question(
                raw_rows(frame),
                relevant_rows,
                fits=lambda rows: approximate_tokens(build_prompt(query.question, rows, columns)) <= budget,
            )
            prompt = build_prompt(
                query.question,
                prompt_rows,
                columns,
                count_tokens=approximate_tokens,
                max_tokens=budget,
            )
            # requests is blocking; run it off the event loop so /health and
            # upload embedding calls keep being served while the model works.
            result = await asyncio.to_thread(answer_with_ollama, prompt)
        else:
            prompt = build_prompt(
                query.question,
                relevant_rows,
                list(frame.columns),
                count_tokens=count_model_tokens,
                max_tokens=model_max_tokens(),
            )
            result = model(
                prompt,
                max_new_tokens=200,
                do_sample=False,
                truncation=True,
            )[0]["generated_text"].strip()
        return QueryResponse(
            answer=result,
            question=query.question,
            document_id=query.document_id,
            relevantRows=relevant_rows,
            columns=list(frame.columns)
        )
    except HTTPException:
        raise
    except Exception as e:
        logger.error(f"Error processing query: {str(e)}", exc_info=True)
        raise HTTPException(status_code=500, detail=str(e))

@app.post("/compute_embedding", response_model=list[float])
async def compute_embedding(compute_embedding: ComputeEmbedding):
    try:
        inputs = tokenizer(compute_embedding.text, return_tensors="pt", truncation=True, padding=True)
        with torch.no_grad():
            embeddings = embedding_model(**inputs).last_hidden_state.mean(dim=1)
        return embeddings.numpy().tolist()[0]
    except Exception as e:
        print(e)
        raise HTTPException(status_code=500, detail=str(e))
    
@app.post("/compute_batch_embedding", response_model=List[List[float]])
async def compute_batch_embedding(compute_embedding: ComputeBatchEmbeddings):
    try:
        inputs = tokenizer(compute_embedding.texts, padding=True, truncation=True, return_tensors="pt")
        with torch.no_grad():
            outputs = embedding_model(**inputs)
        embeddings = outputs.last_hidden_state.mean(dim=1)
        return embeddings.tolist()
    except Exception as e:
        raise HTTPException(status_code=500, detail=str(e))
    
async def general_exception_handler(request, exc):
    logger.error(f"An error occurred: {str(exc)}", exc_info=True)
    return JSONResponse(
        status_code=500,
        content={"message": "An internal error occurred", "detail": str(exc)}
    )