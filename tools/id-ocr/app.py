"""
CAPITRA ID card reader: a small web service on our own server that reads Egyptian national ID card photos with EasyOCR.
Nothing leaves the server. Only the CAPITRA API calls it (POST /read); set OCR_KEY to require the same key from the API.

Run:  uvicorn app:app --host 0.0.0.0 --port 8090
"""
import os

from fastapi import FastAPI, File, Form, Header, HTTPException, UploadFile

from reader import CardReader

app = FastAPI(title="CAPITRA ID card reader")
reader = CardReader(os.environ.get("EASYOCR_MODELS") or None)
KEY = os.environ.get("OCR_KEY", "")
MAX_BYTES = 10 * 1024 * 1024


@app.get("/health")
def health():
    return {"ok": True}


@app.post("/read")
async def read(file: UploadFile = File(...), side: str = Form(...), x_ocr_key: str | None = Header(default=None)):
    if KEY and x_ocr_key != KEY:
        raise HTTPException(status_code=401, detail="Wrong reader key.")
    data = await file.read()
    if not data or len(data) > MAX_BYTES:
        raise HTTPException(status_code=400, detail="The photo is empty or larger than 10 MB.")
    try:
        return reader.read(data, side)
    except ValueError as e:
        raise HTTPException(status_code=400, detail=str(e)) from e
