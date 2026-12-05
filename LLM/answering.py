"""Answer generation with a chat model served by Ollama.

When ANSWER_MODEL is set, questions that pandas can't compute exactly are
answered by that model (for example gemma4:12b) instead of the small
flan-t5 pipeline. Ollama runs as its own container, on the GPU if there is
one; see docker-compose.gpu.yml.
"""
import os
import re
from typing import Callable, List, Optional

import requests

ANSWER_MODEL = os.getenv("ANSWER_MODEL", "").strip()
OLLAMA_URL = os.getenv("OLLAMA_URL", "http://ollama:11434").rstrip("/")
# Context window requested from Ollama. 16K tokens fits a 12B model and a few
# hundred spreadsheet rows on a 16 GB GPU.
OLLAMA_NUM_CTX = int(os.getenv("OLLAMA_NUM_CTX", "16384"))
OLLAMA_TIMEOUT_SECONDS = float(os.getenv("OLLAMA_TIMEOUT_SECONDS", "300"))
# Sheets up to this many rows are sent whole, so questions such as "which
# project is due first?" see every row instead of the ten most similar ones.
WHOLE_SHEET_MAX_ROWS = int(os.getenv("WHOLE_SHEET_MAX_ROWS", "300"))

SYSTEM_PROMPT = (
    "You answer questions about a spreadsheet. Use only the rows you are given. "
    "Answer directly in one to three sentences, naming the specific values "
    "(names, dates, amounts) that support the answer. Do not list every row. "
    "If the rows do not contain the answer, say that the spreadsheet does not "
    "have enough information."
)

_THINK_BLOCK = re.compile(r"<think>.*?</think>", re.DOTALL)


def ollama_enabled() -> bool:
    return bool(ANSWER_MODEL)


def approximate_tokens(text: str) -> int:
    # Roughly 3.5 characters per token for English and table text. Errs high,
    # so prompts stay inside the context window.
    return int(len(text) / 3.5) + 1


def prompt_token_budget() -> int:
    # Leave room for the system prompt and the answer.
    return max(1024, OLLAMA_NUM_CTX - 1024)


def answer_with_ollama(prompt: str, post: Callable = requests.post) -> str:
    response = post(
        f"{OLLAMA_URL}/api/chat",
        json={
            "model": ANSWER_MODEL,
            "stream": False,
            "messages": [
                {"role": "system", "content": SYSTEM_PROMPT},
                {"role": "user", "content": prompt},
            ],
            "options": {"temperature": 0, "num_ctx": OLLAMA_NUM_CTX},
        },
        timeout=OLLAMA_TIMEOUT_SECONDS,
    )
    response.raise_for_status()
    content = response.json().get("message", {}).get("content", "")
    return _THINK_BLOCK.sub("", content).strip()


def rows_for_question(
    all_rows: Optional[List[dict]],
    retrieved_rows: List[dict],
    fits: Callable[[List[dict]], bool],
) -> List[dict]:
    """Prefer the whole sheet when it is small enough and fits the prompt whole.

    A sheet that would be cut short could drop the very rows that matched the
    question, so in that case only the matched or retrieved rows are sent.
    """
    if all_rows and len(all_rows) <= WHOLE_SHEET_MAX_ROWS and fits(all_rows):
        return all_rows
    return retrieved_rows
