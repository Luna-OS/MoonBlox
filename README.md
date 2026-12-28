<p align="center"><img src="assets/Images/Voidstrap.png" alt="MoonBlox" width="128" height="128"></p>

<h1 align="center">🌙 MoonBlox</h1>

<p align="center">Ein Roblox-Launcher im <b>Moon-Design</b> (Nachtblau + Lila), basierend auf <a href="https://github.com/KloBraticc/Voidstrap">Voidstrap</a>.<br>Passend zu <a href="https://github.com/Luna-OS/Moon-Cord">Moon-Cord</a> und dem <a href="https://github.com/Luna-OS/Moon-Windows-Theme">Moon-Windows-Theme</a>.</p>

<p align="center"><img src="assets/moon/start.png" alt="Startfenster" width="70%"></p>
<p align="center"><img src="assets/moon/einstellungen.png" alt="Einstellungen" width="90%"></p>

## Was ist anders als bei Voidstrap?

- **Moon-Theme als Standard**: Sternenhimmel, Mondsichel und lila Akzente in Einstellungen, Startfenster, Ladefenster, Installer und Über-Fenster. Die anderen Themes sind alle noch da, unter **Aussehen → Globales Design**.
- **Eigenes Icon**: Mondsichel mit Block, in allen Größen.
- **Umzug aus Voidstrap**: MoonBlox übernimmt Einstellungen, FastFlags, Mods, Themes und Hintergründe aus einem vorhandenen Voidstrap. Voidstrap selbst bleibt unverändert, vorhandene Dateien werden nicht überschrieben. Konten werden nicht mitkopiert, da meldest du dich neu an.
- **Läuft neben Voidstrap**: eigener Ordner, eigener Eintrag unter „Apps“, eigene Updates aus diesem Repository. Roblox-Links öffnet der Launcher, der zuletzt eingerichtet wurde.
- **Testspiele**: Eigener Tab in der Bibliothek mit den noch nicht öffentlichen Spielen, die du testen darfst.
- **Eigene Mods**: Spielnotizen, Pausen-Erinnerung und Robux-Rechner, mit einem Klick installiert unter **MoonBlox Mods → Von MoonBlox**.
- **Eigene Neuigkeiten**: Die News-Seite liest [`assets/news/feed.json`](assets/news/feed.json).

Alles andere kommt von Voidstrap 2.0: FastFlag-Editor, Mods, Kontoverwaltung, Avatar-Editor, Servervorschau, Discord-Status und mehr.

## Installieren (Windows 10 und 11)

1. `MoonBlox.exe` unter [**Releases**](https://github.com/Luna-OS/MoonBlox/releases/latest) herunterladen und starten.
2. Im Installer auf Wunsch **Voidstrap** als Quelle für den Umzug wählen.

MoonBlox braucht die [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0). Die Datei ist nicht signiert. Wenn Windows „Der Computer wurde durch Windows geschützt“ meldet: **Weitere Informationen → Trotzdem ausführen**.

> [!NOTE]
> Fertige Downloads gibt es nur für Windows. Die Linux-Version lässt sich bauen, der Quellcode für macOS, FreeBSD und Android liegt auch hier, heißt dort aber teilweise noch Voidstrap und ist als MoonBlox nicht getestet. Für diese Systeme nimm am besten [das Original](https://github.com/KloBraticc/Voidstrap#installation).

## Selbst bauen

Gebraucht werden das [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0), [Rust mit MSVC](https://rustup.rs) und die Visual Studio C++ Build Tools.

```powershell
git clone --recurse-submodules https://github.com/Luna-OS/MoonBlox.git
cd MoonBlox
powershell -NoProfile -ExecutionPolicy Bypass -File .\publish-all.ps1 -Only windows -NoPause
```

Das Ergebnis liegt in `PublishedBuilds\Windows\MoonBlox.exe`.

Linux:

```bash
dotnet publish src/Voidstrap.Cross/Voidstrap.Cross.csproj -c Release -r linux-x64 --self-contained true -o PublishedBuilds/Linux-x64 -p:EnableWindowsTargeting=true
```

### Neue Version veröffentlichen

1. `VoidstrapVersion` in [`Directory.Build.props`](Directory.Build.props) erhöhen.
2. Unter **Actions → MoonBlox bauen → Run workflow** den Haken bei „Als neue Version veröffentlichen“ setzen.

GitHub baut dann `MoonBlox.exe` und legt den Release an. Installierte MoonBlox-Versionen finden das Update von selbst.

### Neuerungen aus Voidstrap holen

```bash
git remote add upstream https://github.com/KloBraticc/Voidstrap.git
git fetch upstream main
git merge upstream/main
python3 tools/moon/rebrand.py
```

[`tools/moon/rebrand.py`](tools/moon/rebrand.py) benennt nur sichtbare Texte, Datei- und Programmnamen um. Namespaces, Projektnamen und die Mod-Schnittstelle heißen weiter Voidstrap, damit Mods aus Voidstrap laufen und Merges klein bleiben. Das Icon entsteht aus [`tools/moon/icon`](tools/moon/icon).

## Wer steckt dahinter?

- [**Luna**](https://github.com/Luna-OS) – MoonBlox, Moon-Theme und Icon
- [**Bratic**](https://github.com/KloBraticc) und die [Voidstrap-Mitwirkenden](https://github.com/KloBraticc/Voidstrap/graphs/contributors) – Voidstrap, auf dem hier alles aufbaut. Wenn du den Launcher magst, [unterstütze das Original](https://github.com/sponsors/KloBraticc).
- [Corestrap](https://github.com/selvoxel/corestrap), [Fishstrap](https://github.com/fishstrap/fishstrap), [Bloxstrap](https://github.com/bloxstraplabs/bloxstrap) und alle weiteren Projekte aus **Über MoonBlox**

MoonBlox ist ein Fan-Projekt und gehört weder zu Voidstrap noch zur Roblox Corporation. Fehler in MoonBlox bitte [hier melden](https://github.com/Luna-OS/MoonBlox/issues), nicht bei Voidstrap.

## Lizenz

[GPL-3.0](LICENSE), wie Voidstrap. Übernommene Teile behalten ihre Lizenzen, siehe [LICENSE.CORESTRAP](LICENSE.CORESTRAP), [LICENSE.FISHSTRAP](LICENSE.FISHSTRAP), [LICENSES](LICENSES) und [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
