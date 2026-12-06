import pathlib
for ln in pathlib.Path("/opt/kronoschool-qa/secrets/qa-users.txt").read_text().splitlines():
    if ln.startswith("Contraseña"):
        val = ln.split("=", 1)[-1].strip() if "=" in ln else ln.split(":", 1)[-1].strip()
        print(val)
        break
