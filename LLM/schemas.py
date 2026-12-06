"""Request and response bodies for the LLM service's /query endpoint."""
from typing import Annotated, List

from pydantic import BaseModel, StringConstraints

RequiredText = Annotated[str, StringConstraints(strip_whitespace=True, min_length=1)]


class Query(BaseModel):
    # The owner, from the backend's verified sign-in token. Every Qdrant read
    # is filtered by it (see tenancy.py), so it is required.
    user_id: RequiredText
    document_id: RequiredText
    question: str


class QueryResponse(BaseModel):
    # Separate from Query on purpose: responses don't carry the owner.
    question: str
    document_id: str
    answer: str
    relevantRows: list
    # Row payloads are unordered maps, so the sheet's column order is sent alongside.
    columns: List[str] = []
