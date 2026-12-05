"""Per-user isolation for every Qdrant read the LLM service makes.

Each stored row carries the uploader's user_id next to its document_id. Every
search and scroll goes through owner_filter, which requires both, so a
document id on its own never returns another user's rows. The backend sends
the user id taken from the signed-in user's verified token.
"""
from qdrant_client.http import models

USER_ID_FIELD = "user_id"
DOCUMENT_ID_FIELD = "document_id"


def owner_filter(user_id: str, document_id: str) -> models.Filter:
    if not user_id or not str(user_id).strip():
        raise ValueError("user_id is required")
    if not document_id or not str(document_id).strip():
        raise ValueError("document_id is required")
    return models.Filter(
        must=[
            models.FieldCondition(key=USER_ID_FIELD, match=models.MatchValue(value=user_id)),
            models.FieldCondition(key=DOCUMENT_ID_FIELD, match=models.MatchValue(value=document_id)),
        ]
    )
