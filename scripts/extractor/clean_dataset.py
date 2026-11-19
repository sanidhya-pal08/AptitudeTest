"""
Polishes and formats the extracted IndiaBIX questions to match professional exam standards.
"""

import os
import re
import csv
import openpyxl
from openpyxl.styles import Font, PatternFill, Alignment, Border, Side

input_csv = r"E:\coding projects\sanidhya-pal08\AptitudeTest\scripts\extractor\output\IndiaBIX_Master_QuestionBank.csv"
output_csv = r"E:\coding projects\sanidhya-pal08\AptitudeTest\scripts\extractor\output\IndiaBIX_Master_QuestionBank_Polished.csv"
output_xlsx = r"E:\coding projects\sanidhya-pal08\AptitudeTest\scripts\extractor\output\IndiaBIX_Master_QuestionBank_Polished.xlsx"

with open(input_csv, mode="r", encoding="utf-8-sig") as f:
    rows = list(csv.DictReader(f))

polished = []
for r in rows:
    q = r["QuestionText"]
    sub = r["SubTopic"]
    
    # Strip generic boilerplate "[Directions to Solve...]"
    q = re.sub(r'\[Directions to Solve.*?\]\s*\n*', '', q, flags=re.DOTALL).strip()
    
    # Add clear question stems for vocabulary and reasoning
    if sub == "Synonyms" and not q.lower().startswith("choose") and not q.lower().startswith("select"):
        q = f"Choose the word that is nearest in meaning (synonym) to:\n{q}"
    elif sub == "Antonyms" and not q.lower().startswith("choose") and not q.lower().startswith("select"):
        q = f"Choose the word that is most opposite in meaning (antonym) to:\n{q}"
    elif sub == "Analogies" and not q.lower().startswith("choose") and not q.lower().startswith("select"):
        q = f"Choose the pair that best expresses a similar relationship to:\n{q}"
    elif sub == "Sentence Correction" and not q.lower().startswith("which"):
        q = f"Which phrase should replace the bracketed/italicized words to make the sentence correct?\n{q}"
    elif sub == "Statement and Assumption" and not q.lower().startswith("given") and not q.lower().startswith("read"):
        q = f"Read the statement and determine which assumption(s) is/are implicit:\n\n{q}"
        
    r["QuestionText"] = q.strip()
    polished.append(r)

# Write polished CSV
fieldnames = list(rows[0].keys())
with open(output_csv, mode="w", newline="", encoding="utf-8-sig") as f:
    writer = csv.DictWriter(f, fieldnames=fieldnames, quoting=csv.QUOTE_ALL)
    writer.writeheader()
    writer.writerows(polished)

# Write polished XLSX
wb = openpyxl.Workbook()
ws = wb.active
ws.title = "QuestionBank"

header_fill = PatternFill(start_color="1F4E79", end_color="1F4E79", fill_type="solid")
header_font = Font(name="Segoe UI", size=11, bold=True, color="FFFFFF")
data_font = Font(name="Segoe UI", size=10)
border = Border(
    left=Side(style='thin', color='DDDDDD'),
    right=Side(style='thin', color='DDDDDD'),
    top=Side(style='thin', color='DDDDDD'),
    bottom=Side(style='thin', color='DDDDDD')
)

ws.append(fieldnames)
for col_num in range(1, len(fieldnames) + 1):
    cell = ws.cell(row=1, column=col_num)
    cell.fill = header_fill
    cell.font = header_font
    cell.alignment = Alignment(horizontal="center", vertical="center", wrap_text=True)
    
for p in polished:
    ws.append([p[k] for k in fieldnames])
    
for row in ws.iter_rows(min_row=2, max_row=len(polished) + 1, min_col=1, max_col=len(fieldnames)):
    for cell in row:
        cell.font = data_font
        cell.border = border
        cell.alignment = Alignment(vertical="top", wrap_text=True)

col_widths = {
    'A': 22, 'B': 22, 'C': 12, 'D': 45, 'E': 25,
    'F': 20, 'G': 20, 'H': 20, 'I': 20, 'J': 14, 'K': 45
}
for col_letter, width in col_widths.items():
    ws.column_dimensions[col_letter].width = width

wb.save(output_xlsx)
print(f"Successfully generated {len(polished)} polished questions:")
print(f"  CSV:   {output_csv}")
print(f"  Excel: {output_xlsx}")
