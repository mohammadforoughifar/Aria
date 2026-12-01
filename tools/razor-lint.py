#!/usr/bin/env python3
"""لینتِ تلهٔ Razor: پارامترِ string که با متنِ ثابتِ «X.Y» پر شده باشد.

در Blazor اگر مقدارِ یک پارامترِ <b>string</b> را بدونِ @ بنویسی، Razor آن را
متنِ ثابت می‌گیرد (نه عبارتِ C#). یعنی <DiscountPrice Title="p.CampaignTitle" />
رویِ صفحه «p.CampaignTitle» چاپ می‌کند. برایِ پارامترهایِ عددی همین حالت
خودکار عبارت حساب می‌شود — و همین باعث می‌شود باگ فقط رویِ رشته‌ها بی‌صدا بماند.
"""

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent / "Client/Northwind.Client"

IDENT = r"[A-Za-z_][A-Za-z0-9_]*"
DOTTED = re.compile(rf"^{IDENT}(\.{IDENT})+$")
TAG = re.compile(r"<([A-Z][A-Za-z0-9_]*)")
# «@bind-Value=…» و «@onclick=…» نباید به‌عنوانِ پارامترِ ساده دیده شوند
ATTR = re.compile(r"(?<![-@A-Za-z0-9_])([A-Za-z_][A-Za-z0-9_]*)=\"([^\"]*)\"")


def string_params(path: Path) -> set[str]:
    """پارامترهایِ عمومیِ string این کامپوننت."""
    text = path.read_text(encoding="utf-8")
    names = set()

    for m in re.finditer(r"\[Parameter\][^;]*?\bstring\??\s+([A-Za-z_][A-Za-z0-9_]*)", text):
        names.add(m.group(1))

    # پارامترهایی که در امضایِ بلوکی آمده‌اند (Attribute splatting نیست، ولی محضِ احتیاط)
    for m in re.finditer(r"public\s+string\??\s+([A-Za-z_][A-Za-z0-9_]*)\s*\{\s*get;\s*set;", text):
        names.add(m.group(1))

    return names


def main() -> int:
    components: dict[str, tuple[Path, set[str]]] = {}

    for file in ROOT.rglob("*.razor"):
        if "/obj/" in str(file) or "/bin/" in str(file):
            continue
        params = string_params(file)
        if params:
            components[file.stem] = (file, params)

    problems = []
    OPEN_TAG = re.compile(r"<([A-Z][A-Za-z0-9_]*)((?:[^<>\"']|\"[^\"]*\"|'[^']*')*?)/?>", re.S)

    for file in ROOT.rglob("*.razor"):
        if "/obj/" in str(file) or "/bin/" in str(file):
            continue

        text = file.read_text(encoding="utf-8")

        for tag in OPEN_TAG.finditer(text):
            name = tag.group(1)
            if name not in components:
                continue

            _, params = components[name]
            body_start = tag.start(2)

            for match in ATTR.finditer(text, body_start, tag.end(2)):
                attr, value = match.group(1), match.group(2).strip()
                if not value or value.startswith("@") or not DOTTED.match(value):
                    continue
                if attr in params:
                    line_no = text.count("\n", 0, match.start()) + 1
                    problems.append((file.relative_to(ROOT), line_no, name, attr, value))

    for file, line_no, comp, attr, value in problems:
        print(f"{file}:{line_no}:  <{comp} {attr}=\"{value}\">  ← باید {attr}=\"@{value}\" باشد")

    print()
    if problems:
        print(f"{len(problems)} مورد: پارامترِ رشته‌ای با متنِ ثابتِ «X.Y» پر شده است.")
        return 1

    print(f"پاک: هیچ پارامترِ رشته‌ای با متنِ ثابتِ «X.Y» پر نشده است ({len(components)} کامپوننت بررسی شد).")
    return 0


if __name__ == "__main__":
    sys.exit(main())
