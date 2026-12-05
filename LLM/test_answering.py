"""Unit tests for the Ollama answer path.

Run inside the container: docker compose exec llm-service python -m pytest test_answering.py
"""
import importlib
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))


def load(monkeypatch, **env):
    for key, value in env.items():
        monkeypatch.setenv(key, value)
    import answering
    return importlib.reload(answering)


class FakeResponse:
    def __init__(self, payload):
        self.payload = payload

    def raise_for_status(self):
        pass

    def json(self):
        return self.payload


def test_disabled_without_answer_model(monkeypatch):
    monkeypatch.delenv("ANSWER_MODEL", raising=False)
    import answering
    answering = importlib.reload(answering)
    assert not answering.ollama_enabled()


def test_sends_chat_request_and_strips_thinking(monkeypatch):
    answering = load(monkeypatch, ANSWER_MODEL="gemma4:12b", OLLAMA_URL="http://ollama:11434/", OLLAMA_NUM_CTX="8192")
    calls = []

    def fake_post(url, json, timeout):
        calls.append((url, json))
        return FakeResponse({"message": {"content": "<think>hmm</think>\nPrototype Development is due first, on 2024-01-20."}})

    answer = answering.answer_with_ollama("Question: when is the first project due?", post=fake_post)

    assert answer == "Prototype Development is due first, on 2024-01-20."
    url, body = calls[0]
    assert url == "http://ollama:11434/api/chat"
    assert body["model"] == "gemma4:12b"
    assert body["stream"] is False
    assert body["options"]["num_ctx"] == 8192
    assert body["messages"][1]["content"].startswith("Question:")


def test_small_sheets_are_sent_whole_when_they_fit(monkeypatch):
    answering = load(monkeypatch, WHOLE_SHEET_MAX_ROWS="3")
    retrieved = [{"a": 1}]
    always = lambda rows: True
    assert answering.rows_for_question([{"a": 1}, {"a": 2}], retrieved, always) == [{"a": 1}, {"a": 2}]
    assert answering.rows_for_question([{"a": i} for i in range(4)], retrieved, always) == retrieved
    assert answering.rows_for_question(None, retrieved, always) == retrieved


def test_sheet_that_does_not_fit_falls_back_to_matched_rows(monkeypatch):
    answering = load(monkeypatch, WHOLE_SHEET_MAX_ROWS="300")
    matched = [{"name": "Zed"}]
    sheet = [{"name": f"Person {i}"} for i in range(50)] + matched
    assert answering.rows_for_question(sheet, matched, lambda rows: False) == matched
