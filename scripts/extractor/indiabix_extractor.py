"""
IndiaBIX Aptitude Question Extractor for EduAptitude
====================================================
Robust, production-grade scraper for IndiaBIX that extracts:
- Questions with cleaned Unicode math, fractions, and symbols
- Options (A, B, C, D)
- Answer keys
- Detailed step-by-step explanations
- Chart/diagram images downloaded to /Uploads/images/

Exports to clean Excel (.xlsx) and CSV (.csv) for EduAptitude Bulk Upload.
"""

import os
import sys
import re
import csv
import time
import hashlib
import requests
from datetime import datetime
from bs4 import BeautifulSoup

try:
    import openpyxl
    from openpyxl.styles import Font, PatternFill, Alignment, Border, Side
    HAS_OPENPYXL = True
except ImportError:
    HAS_OPENPYXL = False

# Paths
UPLOAD_ROOT = r"E:\coding projects\sanidhya-pal08\AptitudeTest\Uploads"
YEAR_MONTH = datetime.now().strftime("%Y\\%m")
IMAGE_SAVE_DIR = os.path.join(UPLOAD_ROOT, "images", YEAR_MONTH)
IMAGE_URL_PREFIX = f"/uploads/images/{datetime.now().strftime('%Y/%m')}"

HEADERS = {
    "User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/122.0.0.0 Safari/537.36",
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

SUP_MAP = {'0':'⁰','1':'¹','2':'²','3':'³','4':'⁴','5':'⁵','6':'⁶','7':'⁷','8':'⁸','9':'⁹','+':'⁺','-':'⁻','n':'ⁿ','x':'ˣ'}
SUB_MAP = {'0':'₀','1':'₁','2':'₂','3':'₃','4':'₄','5':'₅','6':'₆','7':'₇','8':'₈','9':'₉'}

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
    """Downloads an external diagram image to local uploads and returns the relative path."""
    if not img_url:
        return None
    try:
        ensure_dir(IMAGE_SAVE_DIR)
        full_url = img_url if img_url.startswith("http") else f"https://www.indiabix.com{img_url}"
        ext = os.path.splitext(img_url.split("?")[0])[1].lower() or ".png"
        
        url_hash = hashlib.md5(full_url.encode('utf-8')).hexdigest()[:12]
        filename = f"bix_{topic_slug}_{url_hash}{ext}"
        filepath = os.path.join(IMAGE_SAVE_DIR, filename)
        
        if not os.path.exists(filepath):
            resp = SESSION.get(full_url, timeout=15)
            if resp.status_code == 200:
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
    rows = tbl.find_all('tr')
    if len(rows) == 2:
        r1_tds = rows[0].find_all('td')
        r2_tds = rows[1].find_all('td')
        divisor_tds = [td for td in r2_tds if 'ga-td-divisor' in td.get('class', [])]
        
        r2_idx = 0
        parts = []
        for td in r1_tds:
            classes = td.get('class', [])
            if 'ga-td-divident' in classes:
                num = td.get_text(strip=True)
                den = divisor_tds[r2_idx].get_text(strip=True) if r2_idx < len(divisor_tds) else ''
                r2_idx += 1
                parts.append(f"{num}/{den}" if den else num)
            else:
                txt = td.get_text(strip=True)
                if txt:
                    parts.append(txt)
        return ' '.join(parts)
    return tbl.get_text(separator=' ', strip=True)

def clean_html_content(elem, topic_slug="general"):
    """Converts HTML elements into clean readable text while extracting content images."""
    if not elem:
        return "", None
        
    soup = BeautifulSoup(str(elem), 'html.parser')
    extracted_image_url = None
    
    # 1. Check for diagram images (skip symbol icons)
    for img in soup.find_all('img'):
        src = img.get('src', '')
        is_symbol = False
        for sym_key, sym_val in SYMBOL_GIF_MAP.items():
            if sym_key in src:
                img.replace_with(soup.new_string(sym_val))
                is_symbol = True
                break
        if not is_symbol and src:
            if any(ext in src.lower() for ext in ['.png', '.jpg', '.jpeg', '.gif']) and 'sym-' not in src and 'svg' not in src:
                if not extracted_image_url:
                    local_path = download_image(src, topic_slug)
                    if local_path:
                        extracted_image_url = local_path
            img.decompose()
            
    # 2. Process ga-tbl-answer tables (fractions, mixed numbers)
    for tbl in soup.find_all('table', class_='ga-tbl-answer'):
        flat = flatten_ga_table(tbl)
        tbl.replace_with(soup.new_string(f" {flat} "))
        
    # 3. Process superscripts
    for sup in soup.find_all('sup'):
        t = sup.get_text(strip=True)
        converted = ''.join(SUP_MAP.get(ch, '^' + ch) for ch in t)
        sup.replace_with(soup.new_string(converted))
        
    # 4. Process subscripts
    for sub in soup.find_all('sub'):
        t = sub.get_text(strip=True)
        converted = ''.join(SUB_MAP.get(ch, '_' + ch) for ch in t)
        sub.replace_with(soup.new_string(converted))
        
    # 5. Extract text
    text = soup.get_text(separator=' ', strip=True)
    text = re.sub(r'\s+', ' ', text)
    text = re.sub(r'\s+([;,.:])', r'\1', text)
    return text.strip(), extracted_image_url

def discover_page_urls(base_url, slug, max_pages):
    """Discovers all paginated URLs for a topic sequentially."""
    page_urls = [base_url]
    try:
        resp = SESSION.get(base_url, timeout=20)
        if resp.status_code != 200:
            return page_urls
        soup = BeautifulSoup(resp.text, 'html.parser')
        
        found_codes = []
        for a in soup.find_all('a', class_='page-link'):
            href = a.get('href', '')
            match = re.search(r'/(\d{3})(\d{3})/?$', href)
            if match and slug in href:
                prefix = match.group(1)
                page_num = int(match.group(2))
                found_codes.append((prefix, page_num))
                
        if found_codes:
            prefix = found_codes[0][0]
            max_page_found = max(p for _, p in found_codes)
            target_pages = min(max_page_found, max_pages)
            
            seq_urls = []
            for p in range(1, target_pages + 1):
                p_code = f"{prefix}{p:03d}"
                seq_urls.append(f"{base_url.rstrip('/')}/{p_code}")
            return seq_urls
    except Exception as e:
        print(f"Pagination note for {base_url}: {e}", file=sys.stderr)
        
    return page_urls[:max_pages]

def scrape_topic(category_name, subtopic_name, base_url, max_pages=5):
    """Scrapes questions across pages for a specific IndiaBIX topic."""
    questions = []
    seen_texts = set()
    slug = base_url.strip("/").split("/")[-1]
    
    print(f"\n[{category_name} > {subtopic_name}]")
    page_urls = discover_page_urls(base_url, slug, max_pages)
    print(f"  Fetching up to {len(page_urls)} pages...")

    for p_idx, url in enumerate(page_urls):
        try:
            resp = SESSION.get(url, timeout=20)
            if resp.status_code != 200:
                continue
                
            soup = BeautifulSoup(resp.text, 'html.parser')
            
            direction_text = ""
            direction_img = None
            direction_div = soup.find(class_='direction-div') or soup.find(class_='bix-div-direction')
            if direction_div:
                d_text, d_img = clean_html_content(direction_div, slug)
                if d_text:
                    direction_text = f"[{d_text}]\n\n"
                if d_img:
                    direction_img = d_img

            containers = soup.find_all(class_='bix-div-container')
            for cont in containers:
                qtxt_div = cont.find(class_='bix-td-qtxt')
                if not qtxt_div:
                    continue
                    
                q_text, q_img = clean_html_content(qtxt_div, slug)
                
                # Options extraction
                options = {}
                for letter in ['A', 'B', 'C', 'D', 'E']:
                    opt_div = cont.find(id=lambda x: x and f'tdOptionDt_{letter}_' in x)
                    if opt_div:
                        opt_text, _ = clean_html_content(opt_div, slug)
                        if opt_text:
                            options[letter] = opt_text
                            
                # Special handling for "Spotting Errors" or empty question text
                is_generic = not q_text or bool(re.search(r'solve as per the\s*direction', q_text, re.IGNORECASE))
                if is_generic and len(options) >= 3:
                    formatted_opts = " / ".join(f"({k}) {v}" for k, v in sorted(options.items()) if k != 'E')
                    full_q_text = f"Find the error in the sentence:\n{formatted_opts}".strip()
                else:
                    if not q_text:
                        continue
                    full_q_text = f"{direction_text}{q_text}".strip()
                    
                if full_q_text in seen_texts:
                    continue
                seen_texts.add(full_q_text)
                
                final_img = q_img or direction_img
                
                # Correct Answer
                ans_elem = cont.find(class_='jq-hdnakq')
                ans_val = ans_elem.get('value').strip().upper() if ans_elem and ans_elem.get('value') else ''
                
                # Explanation
                exp_elem = cont.find(class_='bix-ans-description')
                exp_text, exp_img = clean_html_content(exp_elem, slug) if exp_elem else ("", None)
                if not final_img and exp_img:
                    final_img = exp_img
                    
                if len(options) < 4 or ans_val not in options:
                    continue
                    
                distinct_opts = set(options[k] for k in ['A', 'B', 'C', 'D'] if k in options)
                if len(distinct_opts) < 4:
                    continue
                    
                q_num = len(questions) + 1
                if q_num <= 5:
                    difficulty = "Easy"
                elif q_num <= 15:
                    difficulty = "Medium"
                else:
                    difficulty = "Hard"
                    
                questions.append({
                    "Category": category_name,
                    "SubTopic": subtopic_name,
                    "Difficulty": difficulty,
                    "QuestionText": full_q_text,
                    "ImageUrl": final_img or "",
                    "OptionA": options.get('A', ''),
                    "OptionB": options.get('B', ''),
                    "OptionC": options.get('C', ''),
                    "OptionD": options.get('D', ''),
                    "OptionE": options.get('E', ''),
                    "CorrectOption": ans_val,
                    "Explanation": exp_text or "No detailed explanation provided."
                })
                
            time.sleep(0.3)
        except Exception as e:
            print(f"    Error reading {url}: {e}", file=sys.stderr)
            
    print(f"  -> Extracted {len(questions)} clean questions for {subtopic_name}.")
    return questions

def export_to_csv(questions, output_path):
    fieldnames = [
        "Category", "SubTopic", "Difficulty", "QuestionText", "ImageUrl",
        "OptionA", "OptionB", "OptionC", "OptionD", "OptionE", "CorrectOption", "Explanation"
    ]
    with open(output_path, "w", newline="", encoding="utf-8-sig") as f:
        writer = csv.DictWriter(f, fieldnames=fieldnames, quoting=csv.QUOTE_ALL)
        writer.writeheader()
        writer.writerows(questions)
    print(f"Saved CSV: {output_path} ({len(questions)} rows)")

def export_to_excel(questions, output_path):
    if not HAS_OPENPYXL:
        return
        
    wb = openpyxl.Workbook()
    ws = wb.active
    ws.title = "QuestionBank"
    
    headers = [
        "Category", "SubTopic", "Difficulty", "QuestionText", "ImageUrl",
        "OptionA", "OptionB", "OptionC", "OptionD", "OptionE", "CorrectOption", "Explanation"
    ]
    
    header_fill = PatternFill(start_color="1F4E79", end_color="1F4E79", fill_type="solid")
    header_font = Font(name="Segoe UI", size=11, bold=True, color="FFFFFF")
    data_font = Font(name="Segoe UI", size=10)
    border = Border(
        left=Side(style='thin', color='DDDDDD'),
        right=Side(style='thin', color='DDDDDD'),
        top=Side(style='thin', color='DDDDDD'),
        bottom=Side(style='thin', color='DDDDDD')
    )
    
    ws.append(headers)
    for col_num in range(1, len(headers) + 1):
        cell = ws.cell(row=1, column=col_num)
        cell.fill = header_fill
        cell.font = header_font
        cell.alignment = Alignment(horizontal="center", vertical="center", wrap_text=True)
        
    for q in questions:
        row = [
            q["Category"], q["SubTopic"], q["Difficulty"], q["QuestionText"], q["ImageUrl"],
            q["OptionA"], q["OptionB"], q["OptionC"], q["OptionD"], q["OptionE"], q["CorrectOption"], q["Explanation"]
        ]
        ws.append(row)
        
    for row in ws.iter_rows(min_row=2, max_row=len(questions) + 1, min_col=1, max_col=len(headers)):
        for cell in row:
            cell.font = data_font
            cell.border = border
            cell.alignment = Alignment(vertical="top", wrap_text=True)
            
    col_widths = {
        'A': 22, 'B': 22, 'C': 12, 'D': 45, 'E': 25,
        'F': 20, 'G': 20, 'H': 20, 'I': 20, 'J': 20, 'K': 14, 'L': 45
    }
    for col_letter, width in col_widths.items():
        ws.column_dimensions[col_letter].width = width
        
    wb.save(output_path)
    print(f"Saved Excel: {output_path} ({len(questions)} rows)")

def main():
    print("=" * 70)
    print("  EduAptitude - IndiaBIX Question Ingestion Pipeline v2")
    print("=" * 70)
    
    TARGET_TOPICS = [
        # Quantitative Aptitude
        ("Quantitative Aptitude", "Time and Work", "https://www.indiabix.com/aptitude/time-and-work/", 5),
        ("Quantitative Aptitude", "Profit and Loss", "https://www.indiabix.com/aptitude/profit-and-loss/", 5),
        ("Quantitative Aptitude", "Percentages", "https://www.indiabix.com/aptitude/percentage/", 5),
        ("Quantitative Aptitude", "Problems on Trains", "https://www.indiabix.com/aptitude/problems-on-trains/", 5),
        ("Quantitative Aptitude", "Ratio and Proportion", "https://www.indiabix.com/aptitude/ratio-and-proportion/", 5),
        ("Quantitative Aptitude", "Simple Interest", "https://www.indiabix.com/aptitude/simple-interest/", 5),
        ("Quantitative Aptitude", "Compound Interest", "https://www.indiabix.com/aptitude/compound-interest/", 5),
        
        # Logical Reasoning
        ("Logical Reasoning", "Number Series", "https://www.indiabix.com/logical-reasoning/number-series/", 5),
        ("Logical Reasoning", "Analogies", "https://www.indiabix.com/logical-reasoning/analogies/", 5),
        ("Logical Reasoning", "Blood Relations", "https://www.indiabix.com/verbal-reasoning/blood-relation-test/", 5),
        ("Logical Reasoning", "Logical Problems", "https://www.indiabix.com/logical-reasoning/logical-problems/", 5),
        ("Logical Reasoning", "Statement and Assumption", "https://www.indiabix.com/logical-reasoning/statement-and-assumption/", 5),
        
        # Verbal Ability
        ("Verbal Ability", "Spotting Errors", "https://www.indiabix.com/verbal-ability/spotting-errors/", 5),
        ("Verbal Ability", "Sentence Correction", "https://www.indiabix.com/verbal-ability/sentence-correction/", 5),
        ("Verbal Ability", "Synonyms", "https://www.indiabix.com/verbal-ability/synonyms/", 5),
        ("Verbal Ability", "Antonyms", "https://www.indiabix.com/verbal-ability/antonyms/", 5),
    ]
    
    all_questions = []
    
    for cat, sub, url, pages in TARGET_TOPICS:
        topic_qs = scrape_topic(cat, sub, url, max_pages=pages)
        all_questions.extend(topic_qs)
        
    print("\n" + "=" * 70)
    print(f"EXTRACTION COMPLETE: {len(all_questions)} Total Questions Extracted!")
    print("=" * 70)
    
    output_dir = r"E:\coding projects\sanidhya-pal08\AptitudeTest\scripts\extractor\output"
    ensure_dir(output_dir)
    
    csv_path = os.path.join(output_dir, "IndiaBIX_Master_QuestionBank.csv")
    xlsx_path = os.path.join(output_dir, "IndiaBIX_Master_QuestionBank.xlsx")
    
    export_to_csv(all_questions, csv_path)
    if HAS_OPENPYXL:
        export_to_excel(all_questions, xlsx_path)
        
    print(f"\nFiles ready for inspection and upload:")
    print(f"  Excel: {xlsx_path}")
    print(f"  CSV:   {csv_path}")

if __name__ == "__main__":
    main()
