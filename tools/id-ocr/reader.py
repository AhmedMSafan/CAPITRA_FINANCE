"""
Reads a photo of an Egyptian national ID card (front or back) with EasyOCR, on our own server.

Each field comes back with a confidence from 0 to 1. The page marks a field "from card" when the confidence is high and
"please check" when it is low, and the user confirms the values against the card before saving.
"""
from __future__ import annotations

import re
from dataclasses import dataclass, field
from datetime import date

import cv2
import numpy as np

AR_DIGITS = "٠١٢٣٤٥٦٧٨٩"
DIGITS_ALLOW = AR_DIGITS + "0123456789/"
TO_LATIN = str.maketrans(AR_DIGITS + "۰۱۲۳۴۵۶۷۸۹", "0123456789" * 2)

# the card's own words, never part of a name, an address or a job
HEADER = ("جمهورية", "جمهوريه", "مصر", "العربية", "العربيه", "بطاقة", "بطاقه", "تحقيق", "الشخصية", "الشخصيه")
BACK_WORDS = ("ذكر", "انثى", "أنثى", "انثي", "مسلم", "مسلمة", "مسيحي", "مسيحية", "متزوج", "متزوجة", "اعزب", "أعزب", "عزباء",
              "مطلق", "مطلقة", "ارمل", "أرمل", "أرملة", "ارملة", "البطاقة", "سارية", "ساريه", "حتى", "الزوج", "زوج")

GOVERNORATES = [
    (r"القاهرة|القاهره", "Cairo"), (r"الإسكندرية|الاسكندرية|الاسكندريه", "Alexandria"), (r"الجيزة|الجيزه", "Giza"),
    (r"القليوبية|القليوبيه", "Qalyubia"), (r"بورسعيد|بور سعيد", "Port Said"), (r"السويس", "Suez"), (r"دمياط", "Damietta"),
    (r"الدقهلية|الدقهليه", "Dakahlia"), (r"الشرقية|الشرقيه", "Sharqia"), (r"كفر الشيخ", "Kafr El Sheikh"), (r"الغربية|الغربيه", "Gharbia"),
    (r"المنوفية|المنوفيه", "Monufia"), (r"البحيرة|البحيره", "Beheira"), (r"الإسماعيلية|الاسماعيلية|الاسماعيليه", "Ismailia"),
    (r"بني سويف", "Beni Suef"), (r"الفيوم", "Fayoum"), (r"المنيا", "Minya"), (r"أسيوط|اسيوط", "Asyut"), (r"سوهاج", "Sohag"),
    (r"قنا", "Qena"), (r"أسوان|اسوان", "Aswan"), (r"الأقصر|الاقصر", "Luxor"), (r"البحر الأحمر|البحر الاحمر", "Red Sea"),
    (r"الوادي الجديد", "New Valley"), (r"مطروح", "Matrouh"), (r"شمال سيناء", "North Sinai"), (r"جنوب سيناء", "South Sinai"),
]
# national ID digits 8-9: where the person was born
GOV_CODES = {1, 2, 3, 4, 11, 12, 13, 14, 15, 16, 17, 18, 19, 21, 22, 23, 24, 25, 26, 27, 28, 29, 31, 32, 33, 34, 35, 88}

# measured on a real card: 1280 px and 1.3x reads as well as larger sizes in about half the time
DETECT = dict(low_text=0.3, text_threshold=0.5, link_threshold=0.2, width_ths=2.0, mag_ratio=1.3)


@dataclass
class Box:
    x0: float
    y0: float
    x1: float
    y1: float
    text: str
    conf: float


@dataclass
class Line:
    boxes: list[Box] = field(default_factory=list)

    @property
    def text(self) -> str:  # right to left: the rightmost word first
        return " ".join(b.text for b in sorted(self.boxes, key=lambda b: -b.x1)).strip()

    @property
    def conf(self) -> float:
        return float(np.mean([b.conf for b in self.boxes])) if self.boxes else 0.0

    @property
    def y0(self) -> float:
        return min(b.y0 for b in self.boxes)

    @property
    def y1(self) -> float:
        return max(b.y1 for b in self.boxes)

    @property
    def x0(self) -> float:
        return min(b.x0 for b in self.boxes)

    @property
    def x1(self) -> float:
        return max(b.x1 for b in self.boxes)


def to_boxes(res) -> list[Box]:
    out = []
    for pts, text, conf in res:
        xs = [p[0] for p in pts]
        ys = [p[1] for p in pts]
        if text.strip():
            out.append(Box(min(xs), min(ys), max(xs), max(ys), text.strip(), float(conf)))
    return out


def to_lines(boxes: list[Box]) -> list[Line]:
    """Groups words into lines. Noise is dropped first: a box much taller than the text (the photo, the eagle) or read with
    almost no confidence."""
    if not boxes:
        return []
    med = float(np.median([b.y1 - b.y0 for b in boxes]))
    boxes = [b for b in boxes if b.conf >= 0.15 and (b.y1 - b.y0) <= med * 1.8]
    lines: list[Line] = []
    for b in sorted(boxes, key=lambda b: (b.y0 + b.y1) / 2):
        c = (b.y0 + b.y1) / 2
        if lines:
            last = lines[-1]
            lc = float(np.mean([(x.y0 + x.y1) / 2 for x in last.boxes]))
            if abs(c - lc) < med * 0.5:
                last.boxes.append(b)
                continue
        lines.append(Line([b]))
    return lines


def arabic_words(text: str) -> list[str]:
    return [w for w in re.split(r"[\s,،\-./]+", text) if re.fullmatch(r"[ء-ي]{2,}", w)]


def has_digits(text: str) -> bool:
    return bool(re.search(r"[0-9٠-٩]", text))


def wordy(text: str, words: int) -> bool:
    letters = len(re.findall(r"[ء-ي]", text))
    return len(arabic_words(text)) >= words and letters >= max(4, len(re.sub(r"\s", "", text)) * 0.6)


def is_header(text: str) -> bool:
    return any(w in text for w in HEADER)


def id_date(n: str) -> date | None:
    """The birth date a 14-digit national ID holds (1st digit century 2 = 1900s, 3 = 2000s), or None."""
    if not re.fullmatch(r"[23]\d{13}", n):
        return None
    try:
        d = date((1900 if n[0] == "2" else 2000) + int(n[1:3]), int(n[3:5]), int(n[5:7]))
    except ValueError:
        return None
    if d > date.today() or int(n[7:9]) not in GOV_CODES:
        return None
    return d


def find_national_id(digits: str) -> str | None:
    """The 14 digits inside a longer run that make a valid national ID (birth date and governorate code)."""
    found = [digits[i:i + 14] for i in range(0, max(0, len(digits) - 13)) if id_date(digits[i:i + 14])]
    return found[-1] if found else None


def find_dates(digits: str) -> list[date]:
    """Dates in a run of digits where each '/' may have been read as '1' or dropped: yyyy?mm?dd or dd?mm?yyyy."""
    out: list[date] = []
    for m in re.finditer(r"(?=(20\d\d)[1/]?(\d\d)[1/]?(\d\d))", digits):
        y, mo, d = int(m.group(1)), int(m.group(2)), int(m.group(3))
        try:
            out.append(date(y, mo, d))
        except ValueError:
            pass
    for m in re.finditer(r"(?=(\d\d)[1/]?(\d\d)[1/]?(20\d\d))", digits):
        d, mo, y = int(m.group(1)), int(m.group(2)), int(m.group(3))
        try:
            out.append(date(y, mo, d))
        except ValueError:
            pass
    return out


@dataclass
class Field:
    value: str | None
    confidence: float

    def json(self):
        return {"value": self.value, "confidence": round(self.confidence, 2)}


class CardReader:
    def __init__(self, model_dir: str | None = None):
        import easyocr  # loaded once: the models take a few seconds to load

        self.r = easyocr.Reader(["ar", "en"], gpu=False, verbose=False, model_storage_directory=model_dir,
                                download_enabled=model_dir is None)

    # ---- image ----
    @staticmethod
    def load(data: bytes) -> np.ndarray:
        img = cv2.imdecode(np.frombuffer(data, np.uint8), cv2.IMREAD_COLOR)
        if img is None:
            raise ValueError("The file is not a photo that can be read.")
        h, w = img.shape[:2]
        s = min(1.0, 1280 / max(h, w))
        return cv2.resize(img, None, fx=s, fy=s, interpolation=cv2.INTER_AREA) if s < 1 else img

    def oriented(self, img: np.ndarray, side: str) -> tuple[np.ndarray, list[Box], int]:
        """Turns the photo until the card's own words are found (a card is wider than tall, so a tall photo is turned first)."""
        h, w = img.shape[:2]
        turns = [(cv2.ROTATE_90_COUNTERCLOCKWISE, 270), (cv2.ROTATE_90_CLOCKWISE, 90)] if h > w else [(None, 0), (cv2.ROTATE_180, 180)]
        keys = ("بطاقة", "تحقيق", "الشخصية") if side == "FRONT" else ("البطاقة", "سارية", "حتى", "ذكر", "مسلم", "مسيحي", "انثى", "أنثى")
        best = None
        for rot, deg in turns:
            im = cv2.rotate(img, rot) if rot is not None else img
            boxes = to_boxes(self.r.readtext(im, **DETECT))
            score = sum(3 * b.conf for b in boxes if any(k in b.text for k in keys)) + sum(1 for b in boxes if b.conf > 0.5)
            if best is None or score > best[0]:
                best = (score, im, boxes, deg)
            if any(any(k in b.text for k in keys) and b.conf > 0.5 for b in boxes):
                break
        return best[1], best[2], best[3]

    def digits(self, img: np.ndarray, line: Line, full_width: bool = False, thorough: bool = False) -> tuple[str, float]:
        """
        The digits of a line, read again from an enlarged black-and-white crop (the card's zeros are small dots). The quick way reads
        the crop as one line; the thorough way also finds the words in it first (slower, used only when the quick way found nothing).
        """
        h, w = img.shape[:2]
        pad = int((line.y1 - line.y0) * 0.35)
        x0 = 0 if full_width else max(0, int(line.x0) - 4 * pad)
        x1 = w if full_width else min(w, int(line.x1) + 4 * pad)
        crop = img[max(0, int(line.y0) - pad):min(h, int(line.y1) + pad), x0:x1]
        crop = cv2.resize(crop, None, fx=2.5, fy=2.5, interpolation=cv2.INTER_CUBIC)
        g = cv2.cvtColor(crop, cv2.COLOR_BGR2GRAY)
        _, b = cv2.threshold(g, 0, 255, cv2.THRESH_BINARY + cv2.THRESH_OTSU)
        runs = [(t.translate(TO_LATIN), float(c)) for _, t, c in self.r.recognize(b, allowlist=DIGITS_ALLOW, detail=1)]
        if thorough:
            runs += [(t.translate(TO_LATIN), float(c)) for _, t, c in self.r.readtext(b, allowlist=DIGITS_ALLOW, low_text=0.2, text_threshold=0.4)]
        runs.sort(key=lambda x: -len(x[0]))
        return runs[0] if runs else ("", 0.0)

    # ---- the two sides ----
    def read(self, data: bytes, side: str) -> dict:
        side = side.upper()
        if side not in ("FRONT", "BACK"):
            raise ValueError("Choose the front or the back of the card.")
        img, boxes, turned = self.oriented(self.load(data), side)
        lines = to_lines(boxes)
        fields = self.front(img, lines) if side == "FRONT" else self.back(img, lines)
        return {
            "side": side, "turned": turned,
            "fields": {k: v.json() for k, v in fields.items()},
            "lines": [{"text": l.text, "confidence": round(l.conf, 2)} for l in lines],
        }

    def national_id(self, img: np.ndarray, lines: list[Line]) -> Field:
        best = Field(None, 0.0)
        candidates = [l for l in lines if len(re.findall(r"[0-9٠-٩]", l.text)) >= 6]
        # quick first; the slower ways only when the quick way found no valid ID
        for full, thorough in ((False, False), (True, False), (True, True)):
            for l in candidates:
                run, conf = self.digits(img, l, full, thorough)
                n = find_national_id(re.sub(r"\D", "", run))
                if n:
                    # an ID found among other digits is less sure than one read on its own
                    c = conf * (1.0 if len(re.sub(r"\D", "", run)) == 14 else 0.8)
                    if c > best.confidence:
                        best = Field(n, c)
            if best.value:
                break
        return best

    def front(self, img: np.ndarray, lines: list[Line]) -> dict[str, Field]:
        # the name and address are under the header ("بطاقة تحقيق الشخصية"); anything above it is the card's title
        start = next((i + 1 for i, l in enumerate(lines) if "بطاقة" in l.text or "تحقيق" in l.text or "الشخصية" in l.text), 0)
        body = [l for l in lines[start:] if not is_header(l.text) and not re.fullmatch(r"[A-Za-z0-9#\s]+", l.text)]
        name_lines = []
        for l in body:
            if len(name_lines) == 2 or has_digits(l.text):
                break
            if arabic_words(l.text):
                name_lines.append(l)
        rest = body[body.index(name_lines[-1]) + 1:] if name_lines else body
        addr_lines = []
        for l in rest:
            digit_count = len(re.findall(r"[0-9٠-٩]", l.text))
            if len(addr_lines) == 2 or (digit_count >= 6 and not arabic_words(l.text)):
                break
            if arabic_words(l.text):
                addr_lines.append(l)
        name = " ".join(" ".join(arabic_words(l.text)) for l in name_lines)
        address = "، ".join(l.text for l in addr_lines)
        gov = next((g for p, g in GOVERNORATES if re.search(p, address)), None)
        name_conf = min((l.conf for l in name_lines), default=0.0) * (1.0 if len(name.split()) >= 3 else 0.6)
        addr_conf = min((l.conf for l in addr_lines), default=0.0)
        return {
            "nationalId": self.national_id(img, lines),
            "nameAr": Field(name if wordy(name, 2) else None, name_conf),
            "address": Field(address if wordy(address, 2) else None, addr_conf),
            "governorate": Field(gov, addr_conf if gov else 0.0),
        }

    def back(self, img: np.ndarray, lines: list[Line]) -> dict[str, Field]:
        def word(options: dict[str, tuple[str, ...]]) -> Field:
            for b in (b for l in lines for b in l.boxes):
                for value, words in options.items():
                    if any(re.search(rf"(^|\s){w}($|\s)", b.text) for w in words):
                        return Field(value, b.conf)
            return Field(None, 0.0)

        gender = word({"FEMALE": ("أنثى", "انثى", "انثي"), "MALE": ("ذكر",)})
        religion = word({"CHRISTIAN": ("مسيحي", "مسيحية", "مسيحيه"), "MUSLIM": ("مسلم", "مسلمة", "مسلمه")})
        marital = word({"MARRIED": ("متزوج", "متزوجة", "متزوجه"), "DIVORCED": ("مطلق", "مطلقة", "مطلقه"),
                        "WIDOWED": ("أرمل", "ارمل", "أرملة", "ارملة"), "SINGLE": ("أعزب", "اعزب", "عزباء", "آنسة", "انسة")})
        nid = self.national_id(img, lines)

        # the job: the first line of words under the ID number that is not one of the card's words
        num_i = next((i for i, l in enumerate(lines) if len(re.findall(r"[0-9٠-٩]", l.text)) >= 8), -1)
        job = Field(None, 0.0)
        for l in lines[num_i + 1:]:
            words = [w for w in arabic_words(l.text) if w not in BACK_WORDS]
            if words and not any(w in l.text for w in ("سارية", "البطاقة", "حتى")) and not has_digits(l.text):
                job = Field(" ".join(words), l.conf)
                break

        # the expiry: the date on the "البطاقة سارية حتى" line, read again from the whole width of the line
        expiry = Field(None, 0.0)
        exp_line = next((l for l in lines if "سارية" in l.text or "ساريه" in l.text or "حتى" in l.text), None)
        if exp_line is not None:
            ds: list[date] = []
            conf = 0.0
            for thorough in (False, True):
                run, conf = self.digits(img, exp_line, full_width=True, thorough=thorough)
                ds = [d for d in find_dates(re.sub(r"[^\d/]", "", run)) if date(2000, 1, 1) <= d <= date(2100, 1, 1)]
                if ds:
                    break
            if ds:
                d = max(ds)
                # an ID card is valid for 7 years: a date further out, or already long past, is less sure
                sure = conf if date.today().year - 8 <= d.year <= date.today().year + 8 else conf * 0.5
                # a whole, valid date in the card's 7-year window is itself good evidence
                expiry = Field(d.isoformat(), max(sure, 0.7) if sure == conf else sure)
        return {"nationalId": nid, "occupation": job, "gender": gender, "religion": religion, "maritalStatus": marital, "expiryDate": expiry}
