# CAPITRA ID card reader (EasyOCR, CPU). The Arabic and English models are downloaded while the image is built,
# so the running container needs no internet.
FROM python:3.11-slim
RUN apt-get update && apt-get install -y --no-install-recommends libgl1 libglib2.0-0 && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt
ENV EASYOCR_MODELS=/app/models
RUN python -c "import easyocr; easyocr.Reader(['ar','en'], gpu=False, model_storage_directory='/app/models')"
COPY reader.py app.py ./
EXPOSE 8090
CMD ["uvicorn", "app:app", "--host", "0.0.0.0", "--port", "8090", "--workers", "1"]
