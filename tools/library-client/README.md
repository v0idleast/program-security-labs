# Library client

A small client for an educational library REST API. It is separate from StudyForge and shows signing in with client credentials and sending a
Bearer token. Python 3 only, no packages. The API server is not part of this repository.

| File | Purpose |
|---|---|
| `library_client.py` | The client: gets a token, keeps it in memory, renews it, shows the reader, books, loans and summary |
| `test_library_client.py` | Six tests with recorded answers; no server needed |
| `live_check.py` | Starts the server file on this computer and checks the client against it |
| `live_results.json` | Recorded answers, without the token and the client secret |

```bash
python3 library_client.py --url http://127.0.0.1:8080 --book-id BK-20-01
python3 test_library_client.py
python3 live_check.py path/to/server.py
```

The client secret is asked for when the program starts. Never write it into a file or a command.
