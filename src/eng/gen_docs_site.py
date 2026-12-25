#!/usr/bin/env python3
"""Writes the documentation site's page tree and navigation for MkDocs.

Reads git-tracked Markdown files, copies them (same relative paths) into
docs-site/build-site/docs/, rewrites relative links so that every link either points at a page
on the site or at the file on GitHub, and writes docs-site/build-site/mkdocs.yml which inherits
docs-site/mkdocs.yml and adds the navigation.

  python eng/gen_docs_site.py           write build-site/
  python eng/gen_docs_site.py --check   fail when a tracked .md file is neither placed nor
                                        excluded by name below, or a link points at nothing

Run from anywhere; paths are found from this file's own location. Nothing here is committed
output: build-site/ is in .gitignore.
"""
import os
import re
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.dirname(HERE)                      # the repository's src/ folder
ROOT = os.path.dirname(SRC)                      # the repository root
SITE = os.path.join(SRC, "docs-site")
OUT = os.path.join(SITE, "build-site")
DOCS = os.path.join(OUT, "docs")
GITHUB = "https://github.com/RetroCoreLabs/RetroServer/blob/main/"

# The navigation POLICY. Paths are relative to the repository root. The title of each entry is
# the file's first heading, so a renamed heading renames the menu entry.
NAV = [
    ("Home", ["README.md"]),
    ("Applications", ["src/RetroServer.Service/README.md", "src/RetroAdmin.Desktop/README.md"]),
    ("Guides", ["src/docs/STORAGE.md", "src/docs/DOCKER.md", "src/docs/TELEMETRY.md", "src/docs/XMSG-PLUGIN-SERVERS.md", "src/docs/XMSG-NODE-LINKS.md"]),
    ("Plans", ["src/docs/PLAN-XMSG-X25.md", "src/docs/PLAN-DIALUP-ISP.md", "src/docs/PLAN-STORAGE-ADMIN.md"]),
    ("Project", [".github/CONTRIBUTING.md", ".github/SECURITY.md", "src/BUGS.md"]),
]

# Tracked Markdown that is NOT on the site, each with the reason. A new .md file that is in
# neither list makes --check fail, so a page is never left off by accident.
# src/CLAUDE.md and src/README.template.md are not listed: both are gitignored, so they are never
# tracked and never reach the site anyway.
EXCLUDED = {
}

# Files copied beside the pages. (source relative to the root, path inside the site)
ASSETS = [
    ("src/RetroAdmin.Desktop/Assets/RetroAdmin.svg", "assets/logo.svg"),
    ("src/RetroAdmin.Desktop/Assets/RetroAdmin-512.png", "assets/favicon.png"),
]

LINK = re.compile(r"(\]\()([^)\s]+)((?:\s+\"[^\"]*\")?\))")
errors = []


def tracked_markdown():
    out = subprocess.run(["git", "-C", ROOT, "ls-files", "*.md"], capture_output=True, text=True, check=True)
    return [p for p in out.stdout.splitlines() if p]


def tracked_images():
    """Pictures under src/docs/images, copied onto the site at the same place so a page can show them."""
    out = subprocess.run(["git", "-C", ROOT, "ls-files", "src/docs/images"], capture_output=True, text=True, check=True)
    return [p for p in out.stdout.splitlines() if p.lower().endswith((".png", ".jpg", ".svg", ".gif"))]


def placed():
    names = []
    for _, items in NAV:
        for it in items:
            names.append(it)
    return names


def site_path(rel):
    """Where a page lands inside docs/. A leading dot would hide the folder from MkDocs."""
    parts = [part.lstrip(".") for part in rel.split("/")]
    # Material turns a README.md that opens a menu section into that section's landing page, so
    # the section title becomes a link and the page vanishes from the list. An application's
    # README is a page like any other: name it after its folder. The root README stays, as the
    # home page.
    if len(parts) > 1 and parts[-1] == "README.md":
        parts[-1] = parts[-2] + ".md"
    return "/".join(parts)


def first_heading(rel):
    with open(os.path.join(ROOT, rel), encoding="utf-8") as f:
        for line in f:
            if line.startswith("# "):
                return line[2:].strip()
    errors.append(f"{rel}: no first-level heading, so no menu title")
    return rel


def rewrite_links(rel, text, on_site):
    """Relative links to a page on the site stay; others become GitHub links; broken ones are errors."""
    base = os.path.dirname(rel)
    lines = text.split("\n")
    fence = False
    comment = False
    for i, line in enumerate(lines):
        if line.lstrip().startswith("```"):
            fence = not fence
            continue
        if fence:
            continue
        # A link inside an HTML comment (a screenshot waiting to be uncommented) is not on the page.
        if comment:
            comment = "-->" not in line
            continue
        if "<!--" in line and "-->" not in line:
            comment = True
            continue

        def fix(m):
            target = m.group(2)
            if re.match(r"^([a-zA-Z][a-zA-Z0-9+.-]*:|#|//)", target):
                return m.group(0)
            path, hash_, frag = target.partition("#")
            if not path:
                return m.group(0)
            joined = os.path.normpath(os.path.join(base, path)).replace("\\", "/")
            if joined in on_site:
                # Folders starting with a dot are placed without it, so the link must follow.
                return m.group(1) + os.path.relpath(site_path(joined), start=site_path(base) or ".").replace("\\", "/") + hash_ + frag + m.group(3)
            full = os.path.join(ROOT, joined)
            if os.path.exists(full) and not joined.startswith(".."):
                return m.group(1) + GITHUB + joined + hash_ + frag + m.group(3)
            errors.append(f"{rel}: line {i + 1}: link '{target}' points at nothing")
            return m.group(0)

        lines[i] = LINK.sub(fix, line)
    return "\n".join(lines)


def main():
    check_only = "--check" in sys.argv
    tracked = tracked_markdown()
    in_nav = placed()

    for rel in tracked:
        if rel not in in_nav and rel not in EXCLUDED:
            errors.append(f"{rel}: tracked Markdown that is neither in NAV nor in EXCLUDED (eng/gen_docs_site.py)")
    for rel in in_nav:
        if rel not in tracked:
            errors.append(f"{rel}: in NAV but not tracked by git")
    # Checked against git, not the disk: a gitignored file exists on a developer's machine but
    # not in CI's checkout, so a disk check passed locally and failed every CI run (2026-12-02).
    for rel in EXCLUDED:
        if rel not in tracked:
            errors.append(f"{rel}: in EXCLUDED but not tracked by git (remove it from the list)")

    if not check_only:
        if os.path.isdir(OUT):
            shutil.rmtree(OUT)
        os.makedirs(DOCS)
        shutil.copytree(os.path.join(SITE, "overrides"), os.path.join(OUT, "overrides"))
        for src, dest in ASSETS:
            target = os.path.join(DOCS, dest)
            os.makedirs(os.path.dirname(target), exist_ok=True)
            shutil.copyfile(os.path.join(ROOT, src), target)

    images = tracked_images()
    if not check_only:
        for rel in images:
            target = os.path.join(DOCS, site_path(rel))
            os.makedirs(os.path.dirname(target), exist_ok=True)
            shutil.copyfile(os.path.join(ROOT, rel), target)

    # A link to a page or a picture on the site stays a local link; anything else goes to GitHub.
    on_site = set(in_nav) | set(images)
    nav_lines = ["nav:"]
    for section, items in NAV:
        nav_lines.append(f"  - {section}:")
        for rel in items:
            title = first_heading(rel).replace('"', "'")
            nav_lines.append(f'      - "{title}": {site_path(rel)}')
            with open(os.path.join(ROOT, rel), encoding="utf-8") as f:
                text = f.read()
            text = rewrite_links(rel, text, on_site)
            if not check_only:
                dest = os.path.join(DOCS, site_path(rel))
                os.makedirs(os.path.dirname(dest) or DOCS, exist_ok=True)
                with open(dest, "w", encoding="utf-8", newline="\n") as f:
                    f.write(text)

    if errors:
        for e in errors:
            print("ERROR", e, file=sys.stderr)
        return 1

    if not check_only:
        with open(os.path.join(OUT, "mkdocs.yml"), "w", encoding="utf-8", newline="\n") as f:
            f.write("# generated by eng/gen_docs_site.py; edit docs-site/mkdocs.yml or the policy in the script\n")
            f.write("INHERIT: ../mkdocs.yml\n")
            f.write("\n".join(nav_lines) + "\n")
        print(f"wrote {len(in_nav)} pages to {OUT}")
    else:
        print(f"{len(in_nav)} pages placed, {len(EXCLUDED)} excluded, no problems")
    return 0


if __name__ == "__main__":
    sys.exit(main())
