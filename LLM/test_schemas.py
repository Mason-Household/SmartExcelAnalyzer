"""The /query bodies: the owner is required on requests and absent from responses.

Run: cd LLM && python -m pytest test_schemas.py
"""
import os
import sys

import pytest
from pydantic import ValidationError

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from schemas import Query, QueryResponse  # noqa: E402


def test_query_requires_an_owner():
    for user_id in ("", "   "):
        with pytest.raises(ValidationError):
            Query(user_id=user_id, document_id="doc", question="q")
    with pytest.raises(ValidationError):
        Query(document_id="doc", question="q")


def test_responses_build_without_an_owner():
    # Every QueryResponse(...) in main.py is built like this.
    response = QueryResponse(answer="a", question="q", document_id="doc", relevantRows=[], columns=["A"])
    assert "user_id" not in response.model_dump()
