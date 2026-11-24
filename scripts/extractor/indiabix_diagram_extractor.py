"""
IndiaBIX Diagram & Image Question Extractor for EduAptitude
============================================================
Extracts image-based and diagram-rich questions from IndiaBIX:
- Data Interpretation: Bar Charts, Pie Charts, Line Charts
- Non-Verbal Reasoning: Pattern Completion, Figure Matrix, Paper Folding,
  Cubes and Dice, Mirror Images, Water Images, Figure Series, Figure Analogy, Rule Detection
- Verbal Reasoning: Venn Diagrams

Downloads all diagram images to Uploads/images/YYYY/MM/
Generates clean Excel (.xlsx) and CSV (.csv) and automatically ingests into EduAptitude.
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
        
        url_hash = hashlib.md5(full_url.encode('utf-8')).hexdigest()[:12]
        filename = f"bix_{topic_slug}_{url_hash}{ext}"
        filepath = os.path.join(IMAGE_SAVE_DIR, filename)
        
        if not os.path.exists(filepath):
            resp = SESSION.get(full_url, timeout=15)
            if resp.status_code == 200 and len(resp.content) > 50: # Filter out tiny tracking gifs (allow compact diagrams >= 50 bytes)
                with open(filepath, "wb") as f:
                    f.write(resp.content)
            else:
                return None
                
        return f"{IMAGE_URL_PREFIX}/{filename}".replace("\\", "/")
    except Exception as e:
        print(f"Warning: Failed to download image {img_url}: {e}", file=sys.stderr)
        return None

def clean_html_content(elem, topic_slug="diagram"):
    """Converts HTML elements into clean text while extracting diagram image URLs."""
    if not elem:
        return "", None
        
    soup = BeautifulSoup(str(elem), 'html.parser')
    extracted_image_url = None
    
    # 1. Process images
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
            
    # 2. Extract and normalize text
    text = soup.get_text(separator=' ', strip=True)
    text = re.sub(r'\s+', ' ', text)
    text = re.sub(r'\s+([;,.:])', r'\1', text)
    return text.strip(), extracted_image_url

def scrape_container(cont, slug, direction_text="", direction_img=None, category_name="", subtopic_name=""):
    """Extracts a single question dictionary from a bix-div-container."""
    qtxt_div = cont.find(class_='bix-td-qtxt')
    if not qtxt_div:
        return None
        
    q_text, q_img = clean_html_content(qtxt_div, slug)
    final_img = q_img or direction_img
    
    # Options extraction (text and images)
    options = {}
    opt_images = {}
    for letter in ['A', 'B', 'C', 'D', 'E']:
        opt_div = cont.find(id=lambda x: x and f'tdOptionDt_{letter}_' in x)
        if opt_div:
            opt_text, opt_img = clean_html_content(opt_div, f"{slug}_opt")
            if not opt_text and opt_img:
                opt_text = f"Figure ({letter})"
            if opt_text:
                options[letter] = opt_text
            if opt_img:
                opt_images[letter] = opt_img
                
    ans_elem = cont.find(class_='jq-hdnakq')
    ans_val = ans_elem.get('value').strip().upper() if ans_elem and ans_elem.get('value') else ''
    
    exp_elem = cont.find(class_='bix-ans-description')
    exp_text, exp_img = clean_html_content(exp_elem, slug) if exp_elem else ("", None)
    if not final_img and exp_img:
        final_img = exp_img
        
    if len(options) < 4 or ans_val not in options:
        return None
        
    distinct_opts = set(options[k] for k in ['A', 'B', 'C', 'D'] if k in options)
    if len(distinct_opts) < 4:
        return None
        
    full_q_text = f"{direction_text}{q_text}".strip() if direction_text else q_text.strip()
    if not full_q_text and final_img:
        full_q_text = f"Select the correct option that matches or completes the given figure."
    
    return {
        "Category": category_name,
        "SubTopic": subtopic_name,
        "QuestionText": full_q_text,
        "ImageUrl": final_img or "",
        "OptionA": options.get('A', ''),
        "OptionB": options.get('B', ''),
        "OptionC": options.get('C', ''),
        "OptionD": options.get('D', ''),
        "OptionE": options.get('E', ''),
        "OptionAImage": opt_images.get('A', ''),
        "OptionBImage": opt_images.get('B', ''),
        "OptionCImage": opt_images.get('C', ''),
        "OptionDImage": opt_images.get('D', ''),
        "CorrectOption": ans_val,
        "Explanation": exp_text or "No detailed explanation provided."
    }

def scrape_di_topic(category_name, subtopic_name, chart_urls, max_charts=5):
    """Scrapes Data Interpretation topics where each chart page has 5 related questions."""
    questions = []
    seen_keys = set()
    slug = subtopic_name.lower().replace(" ", "-")
    
    print(f"\n[{category_name} > {subtopic_name}]")
    print(f"  Scraping {min(len(chart_urls), max_charts)} chart pages...")
    
    for url in chart_urls[:max_charts]:
        try:
            resp = SESSION.get(url, timeout=20)
            if resp.status_code != 200:
                continue
                
            soup = BeautifulSoup(resp.text, 'html.parser')
            
            direction_text = ""
            direction_img = None
            dd = soup.find(class_='direction-div') or soup.find(class_='bix-div-direction')
            if dd:
                d_text, d_img = clean_html_content(dd, slug)
                if d_text:
                    direction_text = f"[{d_text}]\n\n"
                if d_img:
                    direction_img = d_img
                    
            containers = soup.find_all(class_='bix-div-container')
            chart_count = 0
            for cont in containers:
                q = scrape_container(cont, slug, direction_text, direction_img, category_name, subtopic_name)
                if q:
                    dedup_key = (q["QuestionText"], q["ImageUrl"])
                    if dedup_key not in seen_keys:
                        seen_keys.add(dedup_key)
                        questions.append(q)
                        chart_count += 1
                    
            print(f"    Chart {url.strip('/').split('/')[-1]}: {chart_count} questions extracted (Image: {bool(direction_img)})")
            time.sleep(0.2)
        except Exception as e:
            print(f"    Error reading {url}: {e}", file=sys.stderr)
            
    # Assign balanced difficulty
    for idx, q in enumerate(questions):
        mod = idx % 3
        q["Difficulty"] = "Easy" if mod == 0 else ("Medium" if mod == 1 else "Hard")
        
    print(f"  -> Total {len(questions)} clean questions for {subtopic_name}.")
    return questions

def discover_nv_pages(base_url, slug, max_pages=4):
    """Discovers paginated URLs for Non-Verbal reasoning topics."""
    page_urls = [base_url]
    try:
        resp = SESSION.get(base_url, timeout=15)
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
            target = min(max_page_found, max_pages)
            clean_base = base_url.rstrip('/')
            seq_urls = [f"{clean_base}/{prefix}{p:03d}" for p in range(1, target + 1)]
            return seq_urls
    except Exception as e:
        print(f"Pagination note for {base_url}: {e}", file=sys.stderr)
    return page_urls[:max_pages]

def scrape_nv_topic(category_name, subtopic_name, base_url, max_pages=4):
    """Scrapes Non-Verbal reasoning topics where each question has its own figure diagram."""
    questions = []
    seen_keys = set()
    slug = base_url.strip("/").split("/")[-1]
    
    print(f"\n[{category_name} > {subtopic_name}]")
    page_urls = discover_nv_pages(base_url, slug, max_pages)
    print(f"  Fetching up to {len(page_urls)} pages...")
    
    for url in page_urls:
        try:
            resp = SESSION.get(url, timeout=20)
            if resp.status_code != 200:
                continue
                
            soup = BeautifulSoup(resp.text, 'html.parser')
            
            direction_text = ""
            direction_img = None
            dd = soup.find(class_='direction-div') or soup.find(class_='bix-div-direction')
            if dd:
                d_text, d_img = clean_html_content(dd, slug)
                if d_text:
                    direction_text = f"[{d_text}]\n\n"
                if d_img:
                    direction_img = d_img
                    
            containers = soup.find_all(class_='bix-div-container')
            for cont in containers:
                q = scrape_container(cont, slug, direction_text, direction_img, category_name, subtopic_name)
                if q:
                    # Prefer question image, fallback to direction image
                    if not q["ImageUrl"] and direction_img:
                        q["ImageUrl"] = direction_img
                    
                    has_any_image = bool(q["ImageUrl"] or q.get("OptionAImage"))
                    dedup_key = (q["QuestionText"], q["ImageUrl"], q.get("OptionAImage", ""))
                    if has_any_image and dedup_key not in seen_keys:
                        seen_keys.add(dedup_key)
                        if subtopic_name != "Venn Diagrams":
                            q_num = len(questions) + 1
                            q["QuestionText"] = f"{q['QuestionText']} (Problem {q_num})"
                        questions.append(q)
                        
            time.sleep(0.2)
        except Exception as e:
            print(f"    Error reading {url}: {e}", file=sys.stderr)
            
    # Assign balanced difficulty
    for idx, q in enumerate(questions):
        mod = idx % 3
        q["Difficulty"] = "Easy" if mod == 0 else ("Medium" if mod == 1 else "Hard")
        
    print(f"  -> Total {len(questions)} diagram questions for {subtopic_name}.")
    return questions

def export_to_csv(questions, output_path):
    fieldnames = [
        "Category", "SubTopic", "Difficulty", "QuestionText", "ImageUrl",
        "OptionA", "OptionB", "OptionC", "OptionD", "OptionE",
        "OptionAImage", "OptionBImage", "OptionCImage", "OptionDImage",
        "CorrectOption", "Explanation"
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
        "CorrectOption", "Explanation"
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
            q["OptionA"], q["OptionB"], q["OptionC"], q["OptionD"], q["OptionE"],
            q.get("OptionAImage", ""), q.get("OptionBImage", ""), q.get("OptionCImage", ""), q.get("OptionDImage", ""),
            q["CorrectOption"], q["Explanation"]
        ]
        ws.append(row)
        
    for row in ws.iter_rows(min_row=2, max_row=len(questions) + 1, min_col=1, max_col=len(headers)):
        for cell in row:
            cell.font = data_font
            cell.border = border
            cell.alignment = Alignment(vertical="top", wrap_text=True)
            
    col_widths = {
        'A': 22, 'B': 22, 'C': 12, 'D': 45, 'E': 35,
        'F': 20, 'G': 20, 'H': 20, 'I': 20, 'J': 20,
        'K': 25, 'L': 25, 'M': 25, 'N': 25,
        'O': 14, 'P': 45
    }
    for col_letter, width in col_widths.items():
        ws.column_dimensions[col_letter].width = width
        
    wb.save(output_path)
    print(f"Saved Excel: {output_path} ({len(questions)} questions)")

def auto_upload_to_api(xlsx_path):
    """Automatically calls the backend API Bulk Upload endpoint using Admin credentials."""
    print("\n" + "=" * 70)
    print("  Auto-Ingesting Questions via EduAptitude API (POST api/Question/bulk-upload)")
    print("=" * 70)
    try:
        login_res = SESSION.post("http://localhost:5000/api/Auth/Login", json={
            "email": "admin@test.com",
            "password": "Admin123!",
            "tenantId": "DefaultTenant"
        }, timeout=10)
        
        if login_res.status_code != 200:
            print(f"Admin login failed ({login_res.status_code}): {login_res.text}")
            return
            
        token = login_res.json().get("jwtToken")
        headers = {"Authorization": f"Bearer {token}"}
        
        with open(xlsx_path, "rb") as f:
            files = {"file": (os.path.basename(xlsx_path), f, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")}
            up_res = SESSION.post("http://localhost:5000/api/Question/bulk-upload", headers=headers, files=files, timeout=90)
            
            if up_res.status_code == 200:
                data = up_res.json()
                print(f"Ingestion Result:")
                print(f"  • Total Processed : {data.get('totalRows')}")
                print(f"  • Successfully Added : {data.get('successCount')}")
                print(f"  • Skipped (Duplicates): {data.get('duplicateCount')}")
                print(f"  • Error Count : {len(data.get('errors', []))}")
            else:
                print(f"Upload failed ({up_res.status_code}): {up_res.text}")
    except Exception as e:
        print(f"Auto-upload exception: {e}")

def main():
    import argparse
    parser = argparse.ArgumentParser(description="IndiaBIX Diagram Extractor")
    parser.add_argument("--subtopic", type=str, default="", help="Extract only a specific subtopic (e.g. 'Venn Diagrams')")
    parser.add_argument("--only-venn", action="store_true", help="Extract only Venn Diagrams")
    args, _ = parser.parse_known_args()

    target_subtopic = "Venn Diagrams" if args.only_venn else args.subtopic.strip()

    print("=" * 70)
    print("  EduAptitude - IndiaBIX Diagram & Chart Extractor v2")
    if target_subtopic:
        print(f"  Target Filter: '{target_subtopic}'")
    print("=" * 70)
    
    all_questions = []
    
    # 1. DATA INTERPRETATION (Charts & Graphs with Images)
    di_configs = [
        ("Quantitative Aptitude", "Bar Charts", [
            "https://www.indiabix.com/data-interpretation/bar-charts/",
            "https://www.indiabix.com/data-interpretation/bar-charts/042001",
            "https://www.indiabix.com/data-interpretation/bar-charts/043001",
            "https://www.indiabix.com/data-interpretation/bar-charts/044001",
            "https://www.indiabix.com/data-interpretation/bar-charts/045001"
        ]),
        ("Quantitative Aptitude", "Pie Charts", [
            "https://www.indiabix.com/data-interpretation/pie-charts/",
            "https://www.indiabix.com/data-interpretation/pie-charts/011001",
            "https://www.indiabix.com/data-interpretation/pie-charts/012001",
            "https://www.indiabix.com/data-interpretation/pie-charts/013001",
            "https://www.indiabix.com/data-interpretation/pie-charts/014001"
        ]),
        ("Quantitative Aptitude", "Line Charts", [
            "https://www.indiabix.com/data-interpretation/line-charts/",
            "https://www.indiabix.com/data-interpretation/line-charts/023001",
            "https://www.indiabix.com/data-interpretation/line-charts/024001",
            "https://www.indiabix.com/data-interpretation/line-charts/025001",
            "https://www.indiabix.com/data-interpretation/line-charts/026001"
        ]),
    ]
    
    if not target_subtopic or any(target_subtopic.lower() in cfg[1].lower() for cfg in di_configs):
        for cat, sub, urls in di_configs:
            if not target_subtopic or target_subtopic.lower() in sub.lower():
                qs = scrape_di_topic(cat, sub, urls, max_charts=5)
                all_questions.extend(qs)
        
    # 2. NON-VERBAL REASONING (Figure & Diagram Questions)
    nv_configs = [
        ("Logical Reasoning", "Pattern Completion", "https://www.indiabix.com/non-verbal-reasoning/pattern-completion/", 4),
        ("Logical Reasoning", "Figure Matrix", "https://www.indiabix.com/non-verbal-reasoning/figure-matrix/", 4),
        ("Logical Reasoning", "Paper Folding", "https://www.indiabix.com/non-verbal-reasoning/paper-folding/", 4),
        ("Logical Reasoning", "Cubes and Dice", "https://www.indiabix.com/non-verbal-reasoning/cubes-and-dice/", 4),
        ("Logical Reasoning", "Mirror Images", "https://www.indiabix.com/non-verbal-reasoning/mirror-images/", 4),
        ("Logical Reasoning", "Water Images", "https://www.indiabix.com/non-verbal-reasoning/water-images/", 4),
        ("Logical Reasoning", "Figure Series", "https://www.indiabix.com/non-verbal-reasoning/series/", 4),
        ("Logical Reasoning", "Figure Analogy", "https://www.indiabix.com/non-verbal-reasoning/analogy/", 4),
        ("Logical Reasoning", "Rule Detection", "https://www.indiabix.com/non-verbal-reasoning/rule-detection/", 3),
        ("Logical Reasoning", "Venn Diagrams", "https://www.indiabix.com/verbal-reasoning/venn-diagrams/", 10),
    ]
    
    for cat, sub, url, max_p in nv_configs:
        if not target_subtopic or target_subtopic.lower() in sub.lower():
            qs = scrape_nv_topic(cat, sub, url, max_pages=max_p)
            all_questions.extend(qs)
        
    print("\n" + "=" * 70)
    print(f"Total Diagram Questions Extracted: {len(all_questions)}")
    image_count = sum(1 for q in all_questions if q["ImageUrl"] or q.get("OptionAImage"))
    print(f"Questions with Localized Images: {image_count}")
    print("=" * 70)
    
    out_dir = r"E:\coding projects\sanidhya-pal08\AptitudeTest\scripts\extractor\output"
    ensure_dir(out_dir)
    
    ts = datetime.now().strftime("%Y%m%d_%H%M%S")
    prefix = f"IndiaBIX_{target_subtopic.replace(' ', '_')}" if target_subtopic else "IndiaBIX_Diagrams"
    csv_path = os.path.join(out_dir, f"{prefix}_{ts}.csv")
    xlsx_path = os.path.join(out_dir, f"{prefix}_{ts}.xlsx")
    
    export_to_csv(all_questions, csv_path)
    export_to_excel(all_questions, xlsx_path)
    
    # Auto ingest into database via API
    auto_upload_to_api(xlsx_path)
    
    return xlsx_path, csv_path, len(all_questions), image_count

if __name__ == "__main__":
    main()
