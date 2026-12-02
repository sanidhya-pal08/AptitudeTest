"""
IndiaBIX Batch 2 Extractor for EduAptitude (~300+ Diverse Questions)
====================================================================
Extracts ~300+ fresh, non-duplicate questions across all types:
- Quantitative Aptitude (Time & Distance, Pipes & Cistern, Boats & Streams, Ages, Average, Probability, P&C, Calendar, Clock, Partnership)
- Logical Reasoning - Analytical/Verbal (Syllogism, Direction Sense, Letter & Symbol Series, Logical Deduction, Statement & Conclusion)
- Logical Reasoning - Visual/Diagrams (Embedded Images, Paper Cutting, Dot Situation, Analytical Reasoning, Character Puzzles, Dice, Grouping of Images)
- Verbal Ability (Idioms & Phrases, One Word Substitutes, Change of Voice, Change of Speech, Completing Statements)

Downloads all diagram images locally to Uploads/images/YYYY/MM/
and exports CSV/XLSX for EduAptitude Bulk Upload.
"""

import os
import sys
import re
import csv
import time
import hashlib
import argparse
import requests
from datetime import datetime
from bs4 import BeautifulSoup

try:
    import openpyxl
    from openpyxl.styles import Font, PatternFill, Alignment, Border, Side
    HAS_OPENPYXL = True
except ImportError:
    HAS_OPENPYXL = False

UPLOAD_ROOT = r"E:\coding projects\sanidhya-pal08\AptitudeTest\Uploads"
YEAR_MONTH = datetime.now().strftime("%Y\\%m")
IMAGE_SAVE_DIR = os.path.join(UPLOAD_ROOT, "images", YEAR_MONTH)
IMAGE_URL_PREFIX = f"/uploads/images/{datetime.now().strftime('%Y/%m')}"

HEADERS = {
    "User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36",
    "Accept": "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,*/*;q=0.8",
    "Accept-Language": "en-US,en;q=0.9",
}

SYMBOL_GIF_MAP = {
    "sym-obracket": "[",
    "sym-cbracket": "]",
    "sym-aeq": "≈",
    "sym-pm": "±",
    "sym-sqrt": "√",
    "sym-mul": "×",
    "sym-div": "÷",
    "sym-deg": "°",
    "sym-pi": "π",
}

SUP_MAP = {'0': '⁰', '1': '¹', '2': '²', '3': '³', '4': '⁴', '5': '⁵', '6': '⁶', '7': '⁷', '8': '⁸', '9': '⁹', '+': '⁺', '-': '⁻', 'n': 'ⁿ', 'x': 'ˣ'}
SUB_MAP = {'0': '₀', '1': '₁', '2': '₂', '3': '₃', '4': '₄', '5': '₅', '6': '₆', '7': '₇', '8': '₈', '9': '₉'}


def ensure_dir(path):
    if not os.path.exists(path):
        os.makedirs(path, exist_ok=True)


def get_session():
    s = requests.Session()
    s.headers.update(HEADERS)
    adapter = requests.adapters.HTTPAdapter(max_retries=3)
    s.mount("https://", adapter)
    s.mount("http://", adapter)
    return s


SESSION = get_session()


def download_image(img_url, topic_slug):
    """Downloads an external diagram image to local Uploads and returns relative URL."""
    if not img_url:
        return None
    try:
        ensure_dir(IMAGE_SAVE_DIR)
        full_url = img_url if img_url.startswith("http") else f"https://www.indiabix.com{img_url}"
        ext = os.path.splitext(img_url.split("?")[0])[1].lower() or ".png"

        url_hash = hashlib.md5(full_url.encode("utf-8")).hexdigest()[:12]
        filename = f"bix_{topic_slug}_{url_hash}{ext}"
        filepath = os.path.join(IMAGE_SAVE_DIR, filename)

        if not os.path.exists(filepath):
            resp = SESSION.get(full_url, timeout=15)
            if resp.status_code == 200 and len(resp.content) > 50:
                with open(filepath, "wb") as f:
                    f.write(resp.content)
            else:
                return None

        return f"{IMAGE_URL_PREFIX}/{filename}".replace("\\", "/")
    except Exception as e:
        print(f"Warning: Failed to download image {img_url}: {e}", file=sys.stderr)
        return None


def flatten_ga_table(tbl):
    """Flattens IndiaBIX fraction/formula table into clean readable text."""
    rows = tbl.find_all("tr")
    if len(rows) == 2:
        r1_tds = rows[0].find_all("td")
        r2_tds = rows[1].find_all("td")
        divisor_tds = [td for td in r2_tds if "ga-td-divisor" in td.get("class", [])]

        r2_idx = 0
        parts = []
        for td in r1_tds:
            classes = td.get("class", [])
            if "ga-td-divident" in classes:
                num = td.get_text(strip=True)
                den = divisor_tds[r2_idx].get_text(strip=True) if r2_idx < len(divisor_tds) else ""
                r2_idx += 1
                parts.append(f"{num}/{den}" if den else num)
            else:
                txt = td.get_text(strip=True)
                if txt:
                    parts.append(txt)
        return " ".join(parts)
    return tbl.get_text(separator=" ", strip=True)


def clean_html_content(elem, topic_slug="general"):
    """Converts HTML elements into clean text while extracting diagram image URLs."""
    if not elem:
        return "", None

    soup = BeautifulSoup(str(elem), "html.parser")
    extracted_image_url = None

    for img in soup.find_all("img"):
        src = img.get("src", "")
        is_symbol = False
        for sym_key, sym_val in SYMBOL_GIF_MAP.items():
            if sym_key in src:
                img.replace_with(soup.new_string(sym_val))
                is_symbol = True
                break
        if not is_symbol and src:
            if any(ext in src.lower() for ext in [".png", ".jpg", ".jpeg", ".gif", ".webp"]) and "sym-" not in src and "svg" not in src:
                if not extracted_image_url:
                    local_path = download_image(src, topic_slug)
                    if local_path:
                        extracted_image_url = local_path
            img.decompose()

    for tbl in soup.find_all("table", class_="ga-tbl-answer"):
        flat = flatten_ga_table(tbl)
        tbl.replace_with(soup.new_string(f" {flat} "))

    for sup in soup.find_all("sup"):
        t = sup.get_text(strip=True)
        converted = "".join(SUP_MAP.get(ch, "^" + ch) for ch in t)
        sup.replace_with(soup.new_string(converted))

    for sub in soup.find_all("sub"):
        t = sub.get_text(strip=True)
        converted = "".join(SUB_MAP.get(ch, "_" + ch) for ch in t)
        sub.replace_with(soup.new_string(converted))

    # Preserve ordered list numbering ((1), (2) / I., II.) for Syllogism & Logical Deduction
    roman_map = ["I", "II", "III", "IV", "V", "VI"]
    for ol in soup.find_all("ol"):
        classes = " ".join(ol.get("class", []))
        use_roman = ("roman" in classes.lower()) or ("-i" in classes.lower()) or (ol.get("type") == "I")
        for idx, li in enumerate(ol.find_all("li", recursive=False)):
            label = f"{roman_map[idx]}." if (use_roman and idx < len(roman_map)) else f"({idx + 1})"
            li.insert(0, soup.new_string(f" {label} "))
        ol.unwrap()

    for ul in soup.find_all("ul"):
        for li in ul.find_all("li", recursive=False):
            li.insert(0, soup.new_string(" • "))
        ul.unwrap()

    text = soup.get_text(separator=" ", strip=True)
    text = re.sub(r"\s+", " ", text)
    text = re.sub(r"\s+([;,.:])", r"\1", text)
    return text.strip(), extracted_image_url


def discover_page_urls(base_url, slug, max_pages):
    """Discovers paginated URLs for a topic sequentially."""
    page_urls = [base_url]
    try:
        resp = SESSION.get(base_url, timeout=20)
        if resp.status_code != 200:
            return page_urls
        soup = BeautifulSoup(resp.text, "html.parser")

        found_codes = []
        for a in soup.find_all("a", class_="page-link"):
            href = a.get("href", "")
            match = re.search(r"/(\d{3})(\d{3})/?$", href)
            if match and slug in href:
                prefix = match.group(1)
                page_num = int(match.group(2))
                found_codes.append((prefix, page_num))

        if found_codes:
            prefix = found_codes[0][0]
            max_page_found = max(p for _, p in found_codes)
            target_pages = min(max_page_found, max_pages)
            return [f"{base_url.rstrip('/')}/{prefix}{p:03d}" for p in range(1, target_pages + 1)]
    except Exception as e:
        print(f"Pagination note for {base_url}: {e}", file=sys.stderr)

    return page_urls[:max_pages]


def scrape_topic(category_name, subtopic_name, base_url, max_pages=3, is_diagram_topic=False, global_seen_texts=None):
    """Scrapes questions for a given IndiaBIX topic."""
    if global_seen_texts is None:
        global_seen_texts = set()

    questions = []
    slug = base_url.strip("/").split("/")[-1]
    print(f"\n[{category_name} > {subtopic_name}]")
    page_urls = discover_page_urls(base_url, slug, max_pages)
    print(f"  Fetching {len(page_urls)} pages...")

    for url in page_urls:
        try:
            resp = SESSION.get(url, timeout=20)
            if resp.status_code != 200:
                continue

            soup = BeautifulSoup(resp.text, "html.parser")

            direction_text = ""
            direction_img = None
            dd = soup.find(class_="direction-div") or soup.find(class_="bix-div-direction")
            if dd:
                d_text, d_img = clean_html_content(dd, slug)
                if d_text:
                    direction_text = f"[{d_text}]\n\n"
                if d_img:
                    direction_img = d_img

            containers = soup.find_all(class_="bix-div-container")
            for cont in containers:
                qtxt_div = cont.find(class_="bix-td-qtxt")
                if not qtxt_div:
                    continue

                q_text, q_img = clean_html_content(qtxt_div, slug)
                final_img = q_img or direction_img

                options = {}
                opt_images = {}
                for letter in ["A", "B", "C", "D", "E"]:
                    opt_div = cont.find(id=lambda x: x and f"tdOptionDt_{letter}_" in x)
                    if opt_div:
                        opt_text, opt_img = clean_html_content(opt_div, f"{slug}_opt")
                        if not opt_text and opt_img:
                            opt_text = f"Figure ({letter})"
                        if opt_text:
                            options[letter] = opt_text
                        if opt_img:
                            opt_images[letter] = opt_img

                if not q_text and final_img:
                    q_text = "Select the correct option based on the given figure."
                if not q_text:
                    continue

                full_q_text = f"{direction_text}{q_text}".strip() if direction_text else q_text.strip()

                ans_elem = cont.find(class_="jq-hdnakq")
                ans_val = ans_elem.get("value").strip().upper() if ans_elem and ans_elem.get("value") else ""

                exp_elem = cont.find(class_="bix-ans-description")
                exp_text, exp_img = clean_html_content(exp_elem, slug) if exp_elem else ("", None)
                if not final_img and exp_img and is_diagram_topic:
                    final_img = exp_img

                if len(options) < 4 or ans_val not in options:
                    continue

                opt_keys = ["A", "B", "C", "D"] + (["E"] if "E" in options else [])
                distinct_opts = set(options[k].lower() for k in opt_keys if k in options)
                if len(distinct_opts) < len(opt_keys):
                    continue

                if is_diagram_topic:
                    if not (final_img or opt_images):
                        continue
                    q_num = len(questions) + 1
                    full_q_text = f"{full_q_text} (Problem {q_num})"

                norm_key = full_q_text.strip().lower()
                if norm_key in global_seen_texts:
                    continue
                global_seen_texts.add(norm_key)

                questions.append({
                    "Category": category_name,
                    "SubTopic": subtopic_name,
                    "QuestionText": full_q_text,
                    "ImageUrl": final_img or "",
                    "OptionA": options.get("A", ""),
                    "OptionB": options.get("B", ""),
                    "OptionC": options.get("C", ""),
                    "OptionD": options.get("D", ""),
                    "OptionE": options.get("E", ""),
                    "OptionAImage": opt_images.get("A", ""),
                    "OptionBImage": opt_images.get("B", ""),
                    "OptionCImage": opt_images.get("C", ""),
                    "OptionDImage": opt_images.get("D", ""),
                    "CorrectOption": ans_val,
                    "Explanation": exp_text or "No detailed explanation provided.",
                })

            time.sleep(0.2)
        except Exception as e:
            print(f"    Error reading {url}: {e}", file=sys.stderr)

    for idx, q in enumerate(questions):
        mod = idx % 3
        q["Difficulty"] = "Easy" if mod == 0 else ("Medium" if mod == 1 else "Hard")

    print(f"  -> Extracted {len(questions)} clean questions for {subtopic_name}.")
    return questions


def export_to_csv(questions, output_path):
    fieldnames = [
        "Category", "SubTopic", "Difficulty", "QuestionText", "ImageUrl",
        "OptionA", "OptionB", "OptionC", "OptionD", "OptionE",
        "OptionAImage", "OptionBImage", "OptionCImage", "OptionDImage",
        "CorrectOption", "Explanation",
    ]
    with open(output_path, "w", newline="", encoding="utf-8-sig") as f:
        writer = csv.DictWriter(f, fieldnames=fieldnames, quoting=csv.QUOTE_ALL)
        writer.writeheader()
        writer.writerows(questions)
    print(f"Saved CSV: {output_path} ({len(questions)} questions)")


def export_to_excel(questions, output_path):
    if not HAS_OPENPYXL:
        return
    wb = openpyxl.Workbook()
    ws = wb.active
    ws.title = "QuestionBank"

    headers = [
        "Category", "SubTopic", "Difficulty", "QuestionText", "ImageUrl",
        "OptionA", "OptionB", "OptionC", "OptionD", "OptionE",
        "OptionAImage", "OptionBImage", "OptionCImage", "OptionDImage",
        "CorrectOption", "Explanation",
    ]

    header_fill = PatternFill(start_color="1F4E79", end_color="1F4E79", fill_type="solid")
    header_font = Font(name="Segoe UI", size=11, bold=True, color="FFFFFF")
    data_font = Font(name="Segoe UI", size=10)
    border = Border(
        left=Side(style="thin", color="DDDDDD"),
        right=Side(style="thin", color="DDDDDD"),
        top=Side(style="thin", color="DDDDDD"),
        bottom=Side(style="thin", color="DDDDDD"),
    )

    ws.append(headers)
    for col_num in range(1, len(headers) + 1):
        cell = ws.cell(row=1, column=col_num)
        cell.fill = header_fill
        cell.font = header_font
        cell.alignment = Alignment(horizontal="center", vertical="center", wrap_text=True)

    for q in questions:
        ws.append([
            q["Category"], q["SubTopic"], q["Difficulty"], q["QuestionText"], q["ImageUrl"],
            q["OptionA"], q["OptionB"], q["OptionC"], q["OptionD"], q["OptionE"],
            q.get("OptionAImage", ""), q.get("OptionBImage", ""), q.get("OptionCImage", ""), q.get("OptionDImage", ""),
            q["CorrectOption"], q["Explanation"],
        ])

    for row in ws.iter_rows(min_row=2, max_row=len(questions) + 1, min_col=1, max_col=len(headers)):
        for cell in row:
            cell.font = data_font
            cell.border = border
            cell.alignment = Alignment(vertical="top", wrap_text=True)

    col_widths = {
        "A": 22, "B": 24, "C": 12, "D": 48, "E": 35,
        "F": 20, "G": 20, "H": 20, "I": 20, "J": 20,
        "K": 25, "L": 25, "M": 25, "N": 25,
        "O": 14, "P": 48,
    }
    for col_letter, width in col_widths.items():
        ws.column_dimensions[col_letter].width = width

    wb.save(output_path)
    print(f"Saved Excel: {output_path} ({len(questions)} questions)")


def upload_to_api(xlsx_path, api_base_url):
    print(f"\nUploading {os.path.basename(xlsx_path)} to {api_base_url} ...")
    login_res = SESSION.post(f"{api_base_url}/api/Auth/Login", json={
        "email": "admin@test.com",
        "password": "Admin123!",
        "tenantId": "DefaultTenant",
    }, timeout=15)
    if login_res.status_code != 200:
        print(f"Login failed ({login_res.status_code}): {login_res.text}")
        return False

    token = login_res.json().get("jwtToken")
    headers = {"Authorization": f"Bearer {token}"}
    with open(xlsx_path, "rb") as f:
        files = {"file": (os.path.basename(xlsx_path), f, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")}
        up_res = SESSION.post(f"{api_base_url}/api/Question/bulk-upload", headers=headers, files=files, timeout=120)
    if up_res.status_code == 200:
        data = up_res.json()
        print(f"  Success: {data.get('successCount')} added | Failed/Skipped: {data.get('failedCount')}")
        if data.get("errors"):
            print("  Errors sample:", data["errors"][:5])
        return True
    print(f"  Upload failed ({up_res.status_code}): {up_res.text}")
    return False


def main():
    parser = argparse.ArgumentParser(description="Extract Batch 2 (~300+ diverse IndiaBIX questions)")
    parser.add_argument("--api", action="append", default=[], help="API base URL(s) to auto-upload to")
    args = parser.parse_args()

    print("=" * 70)
    print("  EduAptitude - IndiaBIX Batch 2 Extractor (~300+ All-Type Questions)")
    print("=" * 70)

    topic_configs = [
        # --- Quantitative Aptitude (New Topics) ---
        ("Quantitative Aptitude", "Time and Distance", "https://www.indiabix.com/aptitude/time-and-distance/", 3, False),
        ("Quantitative Aptitude", "Pipes and Cistern", "https://www.indiabix.com/aptitude/pipes-and-cistern/", 3, False),
        ("Quantitative Aptitude", "Boats and Streams", "https://www.indiabix.com/aptitude/boats-and-streams/", 3, False),
        ("Quantitative Aptitude", "Problems on Ages", "https://www.indiabix.com/aptitude/problems-on-ages/", 3, False),
        ("Quantitative Aptitude", "Average", "https://www.indiabix.com/aptitude/average/", 3, False),
        ("Quantitative Aptitude", "Probability", "https://www.indiabix.com/aptitude/probability/", 3, False),
        ("Quantitative Aptitude", "Permutation and Combination", "https://www.indiabix.com/aptitude/permutation-and-combination/", 3, False),
        ("Quantitative Aptitude", "Calendar", "https://www.indiabix.com/aptitude/calendar/", 3, False),
        ("Quantitative Aptitude", "Clock", "https://www.indiabix.com/aptitude/clock/", 3, False),
        ("Quantitative Aptitude", "Partnership", "https://www.indiabix.com/aptitude/partnership/", 3, False),

        # --- Logical Reasoning: Verbal & Analytical (New Topics) ---
        ("Logical Reasoning", "Syllogism", "https://www.indiabix.com/verbal-reasoning/syllogism/", 3, False),
        ("Logical Reasoning", "Direction Sense Test", "https://www.indiabix.com/verbal-reasoning/direction-sense-test/", 3, False),
        ("Logical Reasoning", "Letter and Symbol Series", "https://www.indiabix.com/logical-reasoning/letter-and-symbol-series/", 3, False),
        ("Logical Reasoning", "Logical Deduction", "https://www.indiabix.com/logical-reasoning/logical-deduction/", 3, False),
        ("Logical Reasoning", "Statement and Conclusion", "https://www.indiabix.com/logical-reasoning/statement-and-conclusion/", 3, False),

        # --- Logical Reasoning: Visual & Diagram Questions (New Topics) ---
        ("Logical Reasoning", "Embedded Images", "https://www.indiabix.com/non-verbal-reasoning/embedded-images/", 3, True),
        ("Logical Reasoning", "Paper Cutting", "https://www.indiabix.com/non-verbal-reasoning/paper-cutting/", 3, True),
        ("Logical Reasoning", "Dot Situation", "https://www.indiabix.com/non-verbal-reasoning/dot-situation/", 3, True),
        ("Logical Reasoning", "Analytical Reasoning", "https://www.indiabix.com/non-verbal-reasoning/analytical-reasoning/", 3, True),
        ("Logical Reasoning", "Character Puzzles", "https://www.indiabix.com/verbal-reasoning/character-puzzles/", 3, True),
        ("Logical Reasoning", "Dice", "https://www.indiabix.com/verbal-reasoning/dice/", 3, True),
        ("Logical Reasoning", "Grouping of Images", "https://www.indiabix.com/non-verbal-reasoning/grouping-of-images/", 2, True),

        # --- Verbal Ability (New Topics) ---
        ("Verbal Ability", "Idioms and Phrases", "https://www.indiabix.com/verbal-ability/idioms-and-phrases/", 3, False),
        ("Verbal Ability", "One Word Substitutes", "https://www.indiabix.com/verbal-ability/one-word-substitutes/", 3, False),
        ("Verbal Ability", "Change of Voice", "https://www.indiabix.com/verbal-ability/change-of-voice/", 3, False),
        ("Verbal Ability", "Change of Speech", "https://www.indiabix.com/verbal-ability/change-of-speech/", 3, False),
        ("Verbal Ability", "Completing Statements", "https://www.indiabix.com/verbal-ability/completing-statements/", 3, False),
    ]

    all_questions = []
    global_seen = set()
    for cat, sub, url, max_p, is_diag in topic_configs:
        qs = scrape_topic(cat, sub, url, max_pages=max_p, is_diagram_topic=is_diag, global_seen_texts=global_seen)
        all_questions.extend(qs)

    print("\n" + "=" * 70)
    print(f"Total Batch 2 Questions Extracted: {len(all_questions)}")
    img_count = sum(1 for q in all_questions if q["ImageUrl"] or q.get("OptionAImage"))
    print(f"Questions with Diagram Images:     {img_count}")
    print("=" * 70)

    out_dir = r"E:\coding projects\sanidhya-pal08\AptitudeTest\scripts\extractor\output"
    ensure_dir(out_dir)
    ts = datetime.now().strftime("%Y%m%d_%H%M%S")
    csv_path = os.path.join(out_dir, f"IndiaBIX_Batch2_{ts}.csv")
    xlsx_path = os.path.join(out_dir, f"IndiaBIX_Batch2_{ts}.xlsx")

    export_to_csv(all_questions, csv_path)
    export_to_excel(all_questions, xlsx_path)

    for api_url in args.api:
        upload_to_api(xlsx_path, api_url.rstrip("/"))


if __name__ == "__main__":
    main()
