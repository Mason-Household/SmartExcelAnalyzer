"""Cross-user isolation against a real Qdrant.

User A stores a sheet with a unique marker; user B, holding A's document id,
must not get any of A's rows back through any read path the LLM service uses.

Needs a real Qdrant: set QDRANT_URL (the isolation CI job always does).
Locally: docker compose up -d qdrant, then
  cd LLM && QDRANT_URL=http://localhost:6333 QDRANT_API_KEY=local-1234567890abcdef python -m pytest test_isolation.py
"""
import json
import os
import sys
import uuid

import pytest
from qdrant_client import QdrantClient
from qdrant_client.http import models

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import analytics  # noqa: E402
from tenancy import owner_filter  # noqa: E402

MARKER = "MARKER-7f3a-only-for-alice"
VECTOR_SIZE = 4


@pytest.fixture()
def qdrant():
    if not os.getenv("QDRANT_URL"):
        pytest.skip("Set QDRANT_URL to run tests against a real Qdrant.")
    client = QdrantClient(
        url=os.getenv("QDRANT_URL"),
        api_key=os.getenv("QDRANT_API_KEY") or None,
        prefer_grpc=False,
    )
    suffix = uuid.uuid4().hex[:8]
    documents, summaries = f"iso_documents_{suffix}", f"iso_summaries_{suffix}"
    client.create_collection(documents, vectors_config=models.VectorParams(size=VECTOR_SIZE, distance=models.Distance.COSINE))
    client.create_collection(summaries, vectors_config=models.VectorParams(size=1, distance=models.Distance.COSINE))
    for name in (documents, summaries):
        client.create_payload_index(
            name, "user_id",
            field_schema=models.KeywordIndexParams(type=models.KeywordIndexType.KEYWORD, is_tenant=True),
        )
        client.create_payload_index(name, "document_id", field_schema=models.PayloadSchemaType.KEYWORD)
    analytics.invalidate_cache()
    yield client, documents, summaries
    client.delete_collection(documents)
    client.delete_collection(summaries)
    analytics.invalidate_cache()


def store(client, documents, summaries, user_id, document_id, rows):
    client.upsert(documents, points=[
        models.PointStruct(
            id=str(uuid.uuid4()),
            vector=[1.0, 0.0, 0.0, float(i)],
            payload={"user_id": user_id, "document_id": document_id, "content": json.dumps(row)},
        )
        for i, row in enumerate(rows)
    ])
    client.upsert(summaries, points=[models.PointStruct(
        id=str(uuid.uuid4()), vector=[0.0],
        payload={"user_id": user_id, "document_id": document_id,
                 "content": json.dumps({"Summary": {"Columns": list(rows[0].keys())}})},
    )])


def test_other_user_cannot_read_rows_even_with_the_document_id(qdrant):
    client, documents, summaries = qdrant
    alice_doc, bob_doc = str(uuid.uuid4()), str(uuid.uuid4())
    store(client, documents, summaries, "alice", alice_doc, [{"Name": MARKER, "Amount": "10"}, {"Name": "x", "Amount": "5"}])
    store(client, documents, summaries, "bob", bob_doc, [{"Name": "bob row", "Amount": "1"}])

    # Alice sees her sheet, in column order.
    alice_frame = analytics.load_document_dataframe(client, documents, "alice", alice_doc, summaries)
    assert len(alice_frame) == 2
    assert MARKER in alice_frame["Name"].tolist()

    # Bob asks with Alice's document id: the full-sheet path returns nothing.
    bob_frame = analytics.load_document_dataframe(client, documents, "bob", alice_doc, summaries)
    assert bob_frame.empty
    assert analytics.load_column_order(client, summaries, "bob", alice_doc) == []

    # ...and so does vector search, whatever the query.
    # (the same call main.py's /query makes)
    hits = client.query_points(documents, query=[1.0, 0.0, 0.0, 1.0],
                               query_filter=owner_filter("bob", alice_doc), limit=50).points
    assert hits == []

    # Bob's own search over his own document never includes Alice's rows.
    hits = client.query_points(documents, query=[1.0, 0.0, 0.0, 1.0],
                               query_filter=owner_filter("bob", bob_doc), limit=50).points
    assert hits and all(MARKER not in h.payload["content"] for h in hits)


def test_cache_does_not_leak_between_users(qdrant):
    client, documents, summaries = qdrant
    alice_doc = str(uuid.uuid4())
    store(client, documents, summaries, "alice", alice_doc, [{"Name": MARKER}])

    assert not analytics.load_document_dataframe(client, documents, "alice", alice_doc, summaries).empty
    # Alice's frame is now cached; Bob asking for the same id must not get it.
    assert analytics.load_document_dataframe(client, documents, "bob", alice_doc, summaries).empty


@pytest.mark.parametrize("user_id,document_id", [("", "doc"), ("  ", "doc"), ("alice", ""), (None, "doc")])
def test_reads_without_an_owner_are_refused(user_id, document_id):
    with pytest.raises(ValueError):
        owner_filter(user_id, document_id)
