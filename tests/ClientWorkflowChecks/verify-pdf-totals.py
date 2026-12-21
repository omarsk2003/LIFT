"""Verify a downloaded single-day PDF's displayed meal sums, independently of C#.

Usage: python verify-pdf-totals.py DOWNLOADED.pdf [REPORT.json] [AI_STATE.json]
Requires pypdf. Verifies arithmetic, not ingredient nutrition accuracy.
"""
import json
import re
import sys
import unicodedata
from collections import Counter
from decimal import Decimal, ROUND_HALF_UP, ROUND_HALF_EVEN
from pathlib import Path
from pypdf import PdfReader

def normalize_text(value):
    # Embedded Arial Arabic glyph maps can extract Arabic yeh/heh/kaf using
    # equivalent Persian presentation characters. Normalize for comparison only.
    return unicodedata.normalize("NFKC", value).translate(str.maketrans({"ی": "ي", "ک": "ك", "ھ": "ه", "ہ": "ه"}))

pdf = Path(sys.argv[1])
reader = PdfReader(pdf)
text = "\n".join(page.extract_text() or "" for page in reader.pages)
number = r"([0-9]+(?:\.[0-9]+)?)"
pattern = (
    number + r"\s*kcal\s*Calories\s*"
    + number + r"\s*g\s*Protein\s*"
    + number + r"\s*g\s*Carbs\s*"
    + number + r"\s*g\s*Fat"
)
blocks = [tuple(map(Decimal, match)) for match in re.findall(pattern, text)]
if len(blocks) < 2 or len(re.findall(r"(?:Daily|Day\s+\d+)\s+total", text, re.I)) != 1:
    raise SystemExit("Expected one complete daily total and at least one meal with all four labels/units.")
meals, total = blocks[:-1], blocks[-1]
calculated = tuple(sum(row[index] for row in meals) for index in range(4))
if calculated != total:
    raise SystemExit(f"FAIL: displayed meals sum to {calculated}, but PDF total shows {total}")
report = {
    "pdf": pdf.name,
    "pages": len(reader.pages),
    "meal_count": len(meals),
    "columns": ["Calories (kcal)", "Protein (g)", "Carbs (g)", "Fat (g)"],
    "meal_rows": [[str(value) for value in row] for row in meals],
    "calculated_total": [str(value) for value in calculated],
    "pdf_total": [str(value) for value in total],
    "passed": True,
    "scope": "Displayed numeric arithmetic only; not ingredient nutrition verification.",
}
if len(sys.argv) > 3:
    state = json.loads(Path(sys.argv[3]).read_text(encoding="utf-8-sig"))
    source_meals = sorted(state["Meals"], key=lambda row: row["Day"])
    if len({row["Day"] for row in source_meals}) != 1:
        raise SystemExit("AI source comparison currently requires a single-day draft.")
    expected = []
    for row in source_meals:
        protein, carbs, fat = [Decimal(str(row[key])).quantize(Decimal("0.01"), rounding=ROUND_HALF_UP) for key in ("Protein", "Carbs", "Fat")]
        calories = (4 * protein + 4 * carbs + 9 * fat).quantize(Decimal("1"), rounding=ROUND_HALF_EVEN)
        expected.append((calories, protein, carbs, fat))
    if meals != expected:
        raise SystemExit(f"FAIL: PDF rows differ from the actual generated AI state: {meals} != {expected}")
    normalized_status = normalize_text(text)
    english_pending = "pending specialist review" in normalized_status
    arabic_pending = all(word in normalized_status for word in ("بانتظار", "مراجعة", "المختص"))
    if not (("AI estimates" in normalized_status and english_pending) or ("تقديرات" in normalized_status and arabic_pending)):
        raise SystemExit("AI draft PDF must identify estimates and pending specialist review.")
    report["source_comparison"] = {"state_file": Path(sys.argv[3]).name, "meal_rows_match": True, "ai_estimate_label_present": True,
        "status_label_language": "Arabic" if arabic_pending and not english_pending else "English"}
    normalized_text = " ".join(text.split())
    descriptions_match = all(" ".join(row["Description"].split()) in normalized_text for row in source_meals)
    # English recipe text can be compared literally after line-wrap normalization.
    # Arabic glyphs/numbers can be reordered during extraction. Compare normalized
    # tokens within EACH bounded meal row as well as visually reviewing the PDF.
    if all(row["Description"].isascii() for row in source_meals) and not descriptions_match:
        raise SystemExit("The PDF food descriptions do not match the generated English recipes.")
    if any(not row["Description"].isascii() for row in source_meals):
        normalized_pdf = normalize_text(text)
        def tokens(value):
            # RTL extraction can attach a quantity to the preceding word.
            return Counter(re.findall(r"[^\W\d_]+|\d+(?:\.\d+)?", normalize_text(value), re.UNICODE))
        row_results = []
        for index, meal in enumerate(source_meals, 1):
            start = re.search(r"\bMeal\s+" + str(index) + r"\b", normalized_pdf)
            following = re.search(r"\bMeal\s+" + str(index + 1) + r"\b", normalized_pdf[start.end():]) if start else None
            if not start:
                raise SystemExit(f"Missing PDF meal row {index}.")
            row_end = start.end() + following.start() if following else len(normalized_pdf)
            actual_tokens = tokens(normalized_pdf[start.start():row_end])
            expected_tokens = tokens(meal["Name"] + " " + meal["Description"])
            missing = expected_tokens - actual_tokens
            if missing:
                raise SystemExit(f"Arabic meal {index} has missing ingredient/name tokens: {json.dumps(dict(missing), ensure_ascii=True)}")
            row_results.append({"meal_index": index, "name_and_ingredient_tokens_match": True})
        descriptions_match = True
        report["source_comparison"]["arabic_row_checks"] = row_results
        report["source_comparison"]["arabic_visual_review_required"] = True
    report["source_comparison"]["food_descriptions_match"] = descriptions_match
if len(sys.argv) > 2:
    Path(sys.argv[2]).write_text(json.dumps(report, indent=2), encoding="utf-8")
print(json.dumps(report, indent=2))
