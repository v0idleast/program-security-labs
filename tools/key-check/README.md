# Key check

Three small Python programs with the same behaviour and a different form of the compared value: plain text (`original.py`), SHA-256
(`hashed.py`) and an encoded SHA-256 (`encoded.py`). They are a study example, separate from StudyForge; the key in them is not a secret.

```bash
python3 key_check.py   # runs all three with five inputs and compares the answers
```

The example shows why a check on the user's computer is not a security boundary: the program must hold what it compares with. StudyForge
therefore makes such decisions on the server, see [integrity and distribution](../../docs/security/INTEGRITY_AND_DISTRIBUTION.md).
