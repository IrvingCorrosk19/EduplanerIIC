import glob
import json
import os
import re

root = os.path.join(os.path.dirname(__file__), "publish")
safe = "Host=kronoschool-qa-db;Database=kronoschool_qa;Username=kronoschool_qa;Password=from-env;Port=5432"
count = 0
for fp in glob.glob(os.path.join(root, "appsettings*.json")):
    with open(fp, "r", encoding="utf-8") as f:
        raw = f.read()
    new = re.sub(r"Host=[^;\"']+", "Host=kronoschool-qa-db", raw)
    new = re.sub(r"Password=[^;\"']+", "Password=from-env", new)
    if "kronoschool-qa-db" not in new:
        try:
            data = json.loads(raw)
            if isinstance(data, dict) and "ConnectionStrings" in data:
                data["ConnectionStrings"]["DefaultConnection"] = safe
                new = json.dumps(data, indent=2, ensure_ascii=False)
        except Exception:
            pass
    with open(fp, "w", encoding="utf-8") as f:
        f.write(new)
    count += 1
print("sanitized_files", count)
