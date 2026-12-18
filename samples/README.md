# Sample materials

Small lecture files for trying the document pipeline (Deck → Materials) and for the automated
extraction tests. All texts were written for this project.

| File | What it shows |
|---|---|
| `cell-membrane-uk.pdf` | Ukrainian PDF, 2 pages, headings in larger type, page numbers in the footer |
| `photosynthesis-en.pdf` | English PDF, 1 page, numbered section headings |
| `genetics-uk.docx` | Ukrainian Word document with Title/Heading styles, a bulleted list and a table |
| `algorithms-en.txt` | Plain UTF-8 text with numbered headings (`1.`, `1.1`) |
| `infosec-uk-cp1251.txt` | Ukrainian text saved in the legacy Windows-1251 encoding |
| `scanned-page.pdf` | Image-only PDF (no text layer) — processing fails with a "scanned document" message |

`invalid/` holds files that must be rejected:

| File | Expected result |
|---|---|
| `renamed-text.pdf` | 400 — text file renamed to `.pdf` |
| `broken.docx` | 400 — not a valid Word package |
| `random-bytes.txt` | 400 — binary data named `.txt` |
| `lecture-slides.pptx` | 400 — unsupported file type |
| `empty.txt` | 400 — empty file |
| `truncated.pdf` | accepted (valid signature), then processing fails: damaged PDF |
