"""Verify the running FinTrack application against its PostgreSQL database."""

import json
import secrets
from urllib.error import HTTPError
from urllib.request import Request, urlopen

BASE_URL = "http://127.0.0.1:8080"


def request(method, path, status, body=None, token=None):
    headers = {"Content-Type": "application/json"}
    if token:
        headers["Authorization"] = f"Bearer {token}"
    payload = None if body is None else json.dumps(body).encode()
    req = Request(BASE_URL + path, data=payload, headers=headers, method=method)
    try:
        with urlopen(req, timeout=10) as response:
            code, content = response.status, response.read()
    except HTTPError as error:
        code, content = error.code, error.read()
    assert code == status, (method, path, code, content)
    if content and path.startswith("/api/"):
        return json.loads(content)
    return content


def account():
    credentials = {
        "email": f"{secrets.token_hex(8)}@example.com",
        "password": secrets.token_urlsafe(24),
    }
    request("POST", "/api/auth/register", 201, credentials)
    return request("POST", "/api/auth/login", 200, credentials)["token"]


def main():
    assert b'id="root"' in request("GET", "/", 200)
    assert request("GET", "/api/health", 200)["status"] == "ok"
    first, second = account(), account()
    month = "2025-01"
    entries = "/api/entries?month=" + month
    budget = "/api/budget?month=" + month
    entry = {"kind": "expense", "category": "Food", "amountCents": 2500,
             "date": month + "-12", "note": "Smoke test"}
    entry_id = request("POST", "/api/entries", 201, entry, first)["id"]
    entry_path = "/api/entries/" + entry_id
    assert request("GET", entries, 200, token=first)[0]["amountCents"] == 2500
    assert request("GET", entries, 200, token=second) == []
    request("DELETE", entry_path, 404, token=second)
    entry["amountCents"] = 3500
    request("PUT", entry_path, 204, entry, first)
    assert request("GET", entries, 200, token=first)[0]["amountCents"] == 3500
    request("PUT", "/api/budget", 204, {"month": month, "amountCents": 9000}, first)
    assert request("GET", budget, 200, token=first)["amountCents"] == 9000
    assert request("GET", budget, 200, token=second)["amountCents"] == 0
    request("DELETE", entry_path, 204, token=first)
    assert request("GET", entries, 200, token=first) == []
    request("POST", "/api/auth/logout", 204, token=first)
    request("GET", entries, 401, token=first)
    invalid = {"email": "invalid@example.com", "password": "incorrect"}
    for _ in range(6):
        request("POST", "/api/auth/login", 401, invalid)
    request("POST", "/api/auth/login", 429, invalid)
    print("FinTrack PostgreSQL smoke test passed.")


if __name__ == "__main__":
    main()
