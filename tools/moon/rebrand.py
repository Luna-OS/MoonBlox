"""Turns the visible and installed identity of Voidstrap into MoonBlox.

Run it after every merge from upstream:

    python3 tools/moon/rebrand.py          apply
    python3 tools/moon/rebrand.py --check  exit 1 when something still needs renaming

The script only touches text a user or the operating system sees: string literals,
resource values and XAML attributes. Namespaces, type names, project files and
upstream credits stay as they are, so upstream merges keep applying cleanly.
Running it twice changes nothing.
"""

import argparse
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "src"

SKIP_PARTS = {"obj", "bin", "VirtualDisplay", "StudioPlugin"}
SKIP_PREFIXES = ("obj-", "bin-")

KEEP_FILES = {
    "src/Voidstrap.App/Upstream.cs",
    "src/Voidstrap.App/Enums/Theme.cs",
    "src/Voidstrap.App/UI/Elements/About/Pages/LicensesPage.xaml.cs",
    "src/Voidstrap.App/Utility/VoidstrapInstallImport.cs",
}

LOCAL_NAME_FOLDERS = ("src/Voidstrap.Platform.Linux/",)

LOCAL_NAME_FILES = {
    "src/Voidstrap.Cross/LinuxTrayIcon.cs",
    "src/Voidstrap.App/Bootstrapper.cs",
    "src/Voidstrap.App/Installer.cs",
    "src/Voidstrap.App/Paths.cs",
    "src/Voidstrap.App/Extensions/GithubUpdater.cs",
    "src/Voidstrap.App/Integrations/Clipper/LinuxScreenCast.cs",
    "src/Voidstrap.App/Integrations/Overlays/LinuxGameOverlay.cs",
    "src/Voidstrap.App/Integrations/RiShade/LinuxRiShadeShaders.cs",
    "src/Voidstrap.App/UI/LinuxApplicationIdentity.cs",
    "src/Voidstrap.App/UI/LinuxColorPickPortal.cs",
    "src/Voidstrap.App/UI/LinuxFileDialog.cs",
    "src/Voidstrap.App/UI/LinuxFontCatalog.cs",
    "src/Voidstrap.App/UI/LinuxTextFallback.cs",
    "src/Voidstrap.App/Utility/DotNetRuntimeSelection.cs",
    "src/Voidstrap.App/Utility/IconFontLoader.cs",
    "src/Voidstrap.App/Utility/InstallManifest.cs",
    "src/Voidstrap.App/Utility/LinuxDesktopEntry.cs",
    "src/Voidstrap.App/Utility/LinuxRuntimePreflight.cs",
    "src/Voidstrap.App/Utility/LinuxSessionGuard.cs",
    "src/Voidstrap.App/Utility/LinuxSessionHandoff.cs",
    "src/Voidstrap.App/Utility/LinuxStartup.cs",
    "src/Voidstrap.App/Utility/MocktailPerformanceEngine.cs",
    "src/Voidstrap.App/Utility/ModInstallLink.cs",
    "src/Voidstrap.App/Utility/RobloxCacheCleaner.cs",
    "src/Voidstrap.App/Utility/TextFontInstaller.cs",
}

KEEP_RESOURCES = {
    "About.Supporters.Title",
    "About.Translators.Description",
    "Ui.About.BasedOnVoidstrap",
    "Ui.About.Credits.Corestrap",
    "Ui.Main.SupportVoidstrap",
    "Ui.Misc2.ModGeneratorDescription",
    "Ui.Misc3.ThankYouToEveryoneWhoHelps",
    "Ui.VoidstrapMods.PublishTooltip",
}

URL = re.compile(r"[a-z][a-z0-9+.-]*://[^\s\"'<>)\]]+", re.IGNORECASE)
WORD = re.compile(r"(?<![A-Za-z0-9])Voidstrap(?![A-Za-z0-9])(?!\.[A-Z])(?!\.(?:png|ico)\b)(?! Emoji)(?! mods library)")
LOWER = re.compile(r"(?<![A-Za-z0-9_])voidstrap(?![A-Za-z0-9_])")
UPPER = re.compile(r"(?<![A-Za-z0-9])VOIDSTRAP(?![A-Za-z0-9_])(?! MODS LIBRARY)")
TEXT = re.compile(r"(?<![A-Za-z0-9/])Voidstrap")
NAMESPACE_PREFIX = "Voidstrap."
THEME_LINE = re.compile(r"\"(?:UltraGray|Berry)\"|ThemePalette\(")
THEME_LIST_FILE = "src/Voidstrap.App/UI/Elements/Controls/CustomThemePanel.xaml.cs"


def rename_outside_urls(text, *patterns):
    result = []
    last = 0
    for match in URL.finditer(text):
        result.append(rename(text[last : match.start()], patterns))
        result.append(match.group(0))
        last = match.end()
    result.append(rename(text[last:], patterns))
    return "".join(result)


def rename(text, patterns):
    for pattern in patterns:
        text = pattern.sub(moon_name, text)
    return text


def moon_name(match):
    name = match.group(0)
    if name.isupper():
        return "MOONBLOX"
    return "moonblox" if name.islower() else "MoonBlox"


def literal_spans(source):
    """Yields (start, end) of the text inside C# string literals, without interpolation holes."""
    i = 0
    length = len(source)
    while i < length:
        c = source[i]
        if source.startswith("//", i):
            i = source.find("\n", i)
            if i < 0:
                return
        elif source.startswith("/*", i):
            end = source.find("*/", i + 2)
            if end < 0:
                return
            i = end + 2
        elif c == "'":
            i += 1
            while i < length and source[i] != "'":
                i += 2 if source[i] == "\\" else 1
            i += 1
        elif c in "$@\"":
            start = i
            while i < length and source[i] in "$@":
                i += 1
            if i >= length or source[i] != '"':
                i = max(i, start + 1)
                continue
            i = yield from string_spans(source, i, source[start:i])
        else:
            i += 1


def string_spans(source, i, prefix):
    quotes = 0
    while source.startswith('"', i + quotes):
        quotes += 1
    holes = prefix.count("$")
    if quotes >= 3:
        fence = '"' * quotes
        i += quotes
        start = i
        while not source.startswith(fence, i):
            if holes and source.startswith("{" * holes, i):
                yield start, i
                i = skip_hole(source, i + holes)
                start = i
            else:
                i += 1
        yield start, i
        return i + quotes
    if quotes == 2:
        return i + 2
    verbatim = "@" in prefix
    i += 1
    start = i
    while i < len(source):
        c = source[i]
        if c == "\\" and not verbatim:
            i += 2
        elif c == '"':
            if verbatim and source.startswith('""', i):
                i += 2
                continue
            yield start, i
            return i + 1
        elif c == "{" and holes:
            if source.startswith("{{", i):
                i += 2
                continue
            yield start, i
            i = skip_hole(source, i + 1)
            start = i
        else:
            i += 1
    return i


def skip_hole(source, i):
    depth = 1
    while i < len(source) and depth:
        c = source[i]
        if c == '"':
            i += 1
            while source[i] != '"':
                i += 2 if source[i] == "\\" else 1
        elif c == "'":
            i += 1
            while source[i] != "'":
                i += 2 if source[i] == "\\" else 1
        elif c == "{":
            depth += 1
        elif c == "}":
            depth -= 1
        i += 1
    return i


def rebrand_csharp(source, relative):
    if "voidstrap" not in source.lower():
        return source
    owns_names = relative in LOCAL_NAME_FILES or relative.startswith(LOCAL_NAME_FOLDERS)
    patterns = (WORD, UPPER, LOWER) if owns_names else (WORD, UPPER)
    edits = []
    for start, end in literal_spans(source):
        text = source[start:end]
        line_start = source.rfind("\n", 0, start) + 1
        line_end = source.find("\n", end)
        line = source[line_start : line_end if line_end >= 0 else None]
        if text == NAMESPACE_PREFIX or text == "Voidstrap" and (relative == THEME_LIST_FILE or THEME_LINE.search(line)):
            continue
        renamed = rename_outside_urls(text.replace("/Voidstrap;component/", "/MoonBlox;component/"), *patterns)
        if renamed != text:
            edits.append((start, end, renamed))
    for start, end, renamed in reversed(edits):
        source = source[:start] + renamed + source[end:]
    return source


XAML_ATTRIBUTE = re.compile(r'(?P<name>[\w:.]+)="(?P<value>[^"]*Voidstrap[^"]*)"')


def rebrand_xaml(source, relative):
    def attribute(match):
        name, value = match.group("name"), match.group("value")
        if name.startswith("xmlns") or name.startswith("x:") or value.startswith("{"):
            return match.group(0)
        value = value.replace("/Voidstrap;component/", "/MoonBlox;component/")
        return f'{name}="{rename_outside_urls(value, WORD, UPPER)}"'

    return XAML_ATTRIBUTE.sub(attribute, source)


RESX_ENTRY = re.compile(r'(<data name="(?P<key>[^"]+)"[^>]*>\s*<value>)(?P<value>[^<]*)(</value>)')


def rebrand_resx(source, relative):
    def entry(match):
        if match.group("key") in KEEP_RESOURCES:
            return match.group(0)
        return match.group(1) + rename_outside_urls(match.group("value"), TEXT, UPPER) + match.group(4)

    return RESX_ENTRY.sub(entry, source)


PLAIN_FILES = {
    "native/voidlauncher/src/strings.rs": [("Voidstrap", "MoonBlox")],
    "native/voidlauncher/src/main.rs": [('"Voidstrap', '"MoonBlox')],
    "native/voidlauncher/build.rs": [('\\"Voidstrap', '\\"MoonBlox'), ("published Voidstrap.exe", "published MoonBlox.exe")],
    "native/voidlauncher/Cargo.toml": [('name = "Voidstrap"', 'name = "MoonBlox"')],
    "publish-all.ps1": [
        ("Voidstrap.exe", "MoonBlox.exe"),
        ("Voidstrap.dll", "MoonBlox.dll"),
        ("$env:LOCALAPPDATA, 'Voidstrap',", "$env:LOCALAPPDATA, 'MoonBlox',"),
        ("ProductName -ne 'Voidstrap'", "ProductName -ne 'MoonBlox'"),
        ("CompanyName -ne 'Voidstrap'", "CompanyName -ne 'MoonBlox'"),
        ("Executable='Voidstrap'", "Executable='MoonBlox'"),
    ],
    "src/Voidstrap.App/Voidstrap.csproj": [
        ("<AssemblyName>Voidstrap<", "<AssemblyName>MoonBlox<"),
        ("<AssemblyTitle>Voidstrap<", "<AssemblyTitle>MoonBlox<"),
        ("<Product>Voidstrap<", "<Product>MoonBlox<"),
        ("<Company>Voidstrap<", "<Company>MoonBlox<"),
        ("<Authors>Voidstrap Contributors<", "<Authors>Luna and the Voidstrap Contributors<"),
        ("Copyright (c) Voidstrap Contributors. Licensed under MIT.", "Copyright (c) Voidstrap Contributors and Luna. Licensed under GPL-3.0."),
        ("Url>https://github.com/KloBraticc/Voidstrap<", "Url>https://github.com/Luna-OS/MoonBlox<"),
        ("<PackageLicenseExpression>MIT<", "<PackageLicenseExpression>GPL-3.0-only<"),
    ],
    "src/Voidstrap.Cross/Voidstrap.Cross.csproj": [
        ("<AssemblyName>Voidstrap<", "<AssemblyName>MoonBlox<"),
        ('<TrimmerRootAssembly Include="Voidstrap" />', '<TrimmerRootAssembly Include="MoonBlox" />'),
    ],
    "src/Voidstrap.Cross/LinuxTrim.xml": [('fullname="Voidstrap"', 'fullname="MoonBlox"')],
}

IDENTITY_RULES = [
    (re.compile(r"github\.com/KloBraticc/Voidstrap(?=[\"/#)])(?!/blob/main/LICENSE)"), "github.com/Luna-OS/MoonBlox"),
    (re.compile(r"api\.github\.com/repos/KloBraticc/Voidstrap/"), "api.github.com/repos/Luna-OS/MoonBlox/"),
    (
        re.compile(r"raw\.githubusercontent\.com/KloBraticc/Voidstrap/main/(src/Voidstrap\.App/Voidstrap\.png|assets/Images/)"),
        r"raw.githubusercontent.com/Luna-OS/MoonBlox/main/\1",
    ),
    (re.compile(r"\^KloBraticc/"), "^Luna-OS/"),
    (re.compile(r"\"KloBraticc/Voidstrap(?:-Winget)?\""), '"Luna-OS/MoonBlox"'),
    (re.compile(r"\"/KloBraticc/Voidstrap/\""), '"/Luna-OS/MoonBlox/"'),
    (re.compile(r"\"KloBraticc\.Voidstrap\""), '"LunaOS.MoonBlox"'),
    (re.compile(r"io\.github\.KloBraticc\.Voidstrap"), "io.github.luna_os.MoonBlox"),
    (
        re.compile(r"(api\.github\.com/repos/|raw\.githubusercontent\.com/)KloBraticc/VoidstrapNews-/(contents/|main/)feed\.json"),
        r"\1Luna-OS/MoonBlox/\2assets/news/feed.json",
    ),
    (re.compile(r"\{\"Voidstrap\"\}"), '{"MoonBlox"}'),
    (re.compile(r"\"VoidstrapMods\""), '"MoonBloxMods"'),
    (re.compile(r"\"Voidstrap\.(?=OpenSettingsView\"|Mcp\.\")"), '"MoonBlox.'),
    (re.compile(r"(?<=Dark, Light, )(?:Voidstrap|MoonBlox)(?=, Berry)"), "Moon"),
    (re.compile(r"\"VoidstrapApp(?=[\"/])"), '"MoonBlox'),
    (re.compile(r"\"VoidstrapUpdater/"), '"MoonBloxUpdater/'),
    (re.compile(r"\"Voidstrap(?=(?:PendingModInstall|CursorImport|Cleanup\.?|Export\.json|CacheBackup|UrlReceiver)\")"), '"MoonBlox'),
    (re.compile(r"\"VoidstrapLogs\"(?= \+)"), '"MoonBloxLogs"'),
    (re.compile(r"(?<=inside )VoidstrapMods|VoidstrapMods(?= directory)"), "MoonBloxMods"),
]


def wanted(path):
    relative = path.relative_to(ROOT).as_posix()
    if relative in KEEP_FILES or path.name.endswith(".Designer.cs"):
        return False
    return not any(part in SKIP_PARTS or part.startswith(SKIP_PREFIXES) for part in path.relative_to(ROOT).parts)


def read(path):
    return path.read_bytes().decode("utf-8", "surrogateescape")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--check", action="store_true")
    arguments = parser.parse_args()

    handlers = {".cs": rebrand_csharp, ".xaml": rebrand_xaml, ".resx": rebrand_resx}
    changed = []
    for path in sorted(SRC.rglob("*")):
        handler = handlers.get(path.suffix)
        if handler is None or not path.is_file() or not wanted(path):
            continue
        before = after = read(path)
        if path.suffix != ".resx":
            for pattern, replacement in IDENTITY_RULES:
                after = pattern.sub(replacement, after)
        after = handler(after, path.relative_to(ROOT).as_posix())
        if after != before:
            changed.append((path, after))
    for name, replacements in PLAIN_FILES.items():
        path = ROOT / name
        before = after = read(path)
        for old, new in replacements:
            after = after.replace(old, new)
        if after != before:
            changed.append((path, after))

    for path, after in changed:
        if arguments.check:
            print(path.relative_to(ROOT).as_posix())
        else:
            path.write_bytes(after.encode("utf-8", "surrogateescape"))
    print(f"{len(changed)} file(s) {'still need the MoonBlox name' if arguments.check else 'updated'}")
    return 1 if arguments.check and changed else 0


if __name__ == "__main__":
    sys.exit(main())
