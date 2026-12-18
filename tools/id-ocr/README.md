# ID card reader (id-ocr)

Reads photos of Egyptian national ID cards (front and back) for the customer form. It runs on our own server with
[EasyOCR](https://github.com/JaidedAI/EasyOCR) (free, open source); the photos never leave the server.

| Side  | Fields |
|-------|--------|
| Front | national ID, Arabic name, address, governorate |
| Back  | national ID, job, gender, religion, marital status, card expiry date |

Every field comes back with a confidence (0 to 1). The form marks a field **from card** (green) when it is sure and
**please check** (orange) when it is not, and the user ticks "I checked the values against the card" before saving.

## Run with Docker (recommended)

```bash
cd tools/id-ocr
docker build -t capitra-id-ocr .
docker run -d --name capitra-id-ocr --restart unless-stopped -p 127.0.0.1:8090:8090 -e OCR_KEY=change-me capitra-id-ocr
curl http://127.0.0.1:8090/health
```

Needs about 3 GB of disk and 1.5 GB of memory. A card side takes about 10 to 40 seconds on a normal server processor.

## Run without Docker (development)

```bash
cd tools/id-ocr
python -m venv .venv && . .venv/bin/activate        # Windows: .venv\Scripts\activate
pip install -r requirements.txt
uvicorn app:app --host 127.0.0.1 --port 8090
```

The first start downloads the models (about 100 MB) from GitHub.

## Connect the CAPITRA API

In `appsettings.json` (or environment variables `IdOcr__BaseUrl`, `IdOcr__Key`):

```json
"IdOcr": { "BaseUrl": "http://127.0.0.1:8090/", "Key": "change-me" }
```

Try a photo from the command line: `python try.py front.jpg back.jpg`.
