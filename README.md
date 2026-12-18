# Piri

Piri ist ein kleiner, verschlafener Desktop-Begleiter für Windows (und als eigene Version auch für
Mac und Linux, siehe unten). Er läuft auf dem Zweitbildschirm
hin und her, sagt jede halbe Stunde die Uhrzeit an und soll bald den PC überwachen.

![Piri](docs/piri-frames.png)

> Piri ist eine eigene Figur: ein kleines Nachtwesen mit leuchtenden Augen, türkiser Schlafmütze
> mit Mond-Bommel und einer Laterne. Er schläft auf seinem Kissen.
> Die Pixelart wird von `tools/draw_piri.py` gezeichnet und als Text in `src/Piri.Core/Sprites/piri.txt` gespeichert.
> Neu zeichnen + Vorschau: `python tools/draw_piri.py src/Piri.Core/Sprites/piri.txt` und
> `python tools/sprite_preview.py src/Piri.Core/Sprites/piri.txt docs/piri-frames.png`

## Was du brauchst

- **Windows 10 (ab Version 2004) oder Windows 11, 64 Bit.** Sonst nichts: .NET ist schon im Download drin,
  Admin-Rechte braucht Piri nicht.
- **Für die CPU-Temperatur: [Core Temp](https://www.alcpu.com/CoreTemp/).** Installieren und laufen lassen, Piri liest
  die Werte mit. Ohne Core Temp zeigt Piri bei der CPU-Temperatur nur „–“ (alles andere geht trotzdem).
- **Optional:**
  - Ein zweiter Bildschirm. Ohne ihn läuft Piri unten auf dem Hauptbildschirm.
  - Internet für Wetter, Updates und Claude. Ohne Internet geht alles andere trotzdem.
  - Ein Claude-API-Schlüssel nur für „Frag Piri“ bei schweren Fragen (siehe Einstellungen).
  - Musik zeigt Piri bei allem an, was Windows als „Medien“ kennt (Spotify, YouTube im Browser …).

## Piri starten

1. Auf GitHub rechts unter **Releases** die neueste Version öffnen.
2. `Piri-win-x64.zip` herunterladen und entpacken (z. B. nach `C:\Tools\Piri`, nicht nach `C:\Programme`).
3. Im Ordner `Piri.exe` doppelklicken. Windows SmartScreen fragt evtl. nach: „Weitere Informationen“ → „Trotzdem ausführen“.

Blockiert der Browser den Download („Gefährlicher Download blockiert“): Downloads öffnen (Strg+J) → beim Eintrag
„Trotzdem herunterladen“ / „Beibehalten“. Piri ist nicht signiert, deshalb kennt der Browser die Datei nicht.

**Updates:** Piri schaut alle 6 Stunden auf GitHub nach, ob es eine neue Version gibt, und fragt dann in einer
Sprechblase. Erst nach „Updaten“ lädt er sie, startet kurz neu und ist wieder da. Sterne, Einstellungen und Skins
bleiben erhalten. Von Hand: Rechtsklick → „Nach Updates suchen“. Beim Zocken fragt er nicht.

Beenden: Rechtsklick auf Piri → „Piri beenden“, oder über das Symbol unten rechts in der Taskleiste.

## Piri für Mac und Linux

Die Hauptversion ist die Windows-Version. Für Mac und Linux gibt es eine **eigene Version** (`src/Piri.Desktop`),
die so viel wie möglich gleich macht. Was dort fehlt oder eingeschränkt ist, steht in der Tabelle unten und
in Piris Menü unter **„Was kann ich hier nicht?“**.

> Die Mac- und Linux-Version wird automatisch gebaut und getestet, wurde aber noch nicht auf einem echten
> Mac oder Linux-PC ausprobiert. Wenn etwas komisch aussieht: Bescheid sagen.

**Mac (ab macOS 12):**
1. Unter **Releases** `Piri-osx-arm64.zip` (Mac mit M1/M2/M3/M4) oder `Piri-osx-x64.zip` (ältere Intel-Macs) laden.
2. Entpacken und `Piri.app` in den Ordner **Programme** ziehen.
3. Beim ersten Mal: Rechtsklick auf `Piri.app` → **Öffnen** → **Öffnen**. Klappt das nicht:
   Systemeinstellungen → **Datenschutz & Sicherheit** → ganz unten **„Dennoch öffnen“**. (Piri ist nicht bei Apple signiert.)
4. Bei der Musik fragt der Mac einmal, ob Piri Spotify/Musik „steuern“ darf. Piri liest nur, was läuft.

**Linux (64 Bit, z. B. Ubuntu, Fedora, Mint):**
1. Unter **Releases** `Piri-linux-x64.tar.gz` laden.
2. Entpacken: `tar -xzf Piri-linux-x64.tar.gz` und starten: `./Piri/Piri`
3. Braucht X11 oder XWayland (bei Ubuntu & Co. normal da) und einen Desktop mit Transparenz (GNOME, KDE, Cinnamon …).
4. Optional: `playerctl` für die Musik-Anzeige, `nvidia-smi` (kommt mit dem NVIDIA-Treiber) für NVIDIA-Grafikkarten.
   Bei GNOME braucht das Symbol oben die Erweiterung „AppIndicator“.

### Was geht wo?

✅ geht · ⚠️ geht mit Einschränkung · ❌ geht (noch) nicht

| Funktion | Windows | Mac | Linux |
|---|---|---|---|
| Figur, Laufen, Hochheben, Schlafen, Nacht-Modus | ✅ | ✅ | ✅ |
| Uhrzeit, Durst, Sterne, Outfits, eigene Skins | ✅ | ✅ | ✅ |
| CPU-, RAM- und Festplatten-Anzeige | ✅ | ✅ | ✅ |
| Vorschläge (Programm schließen, Temp aufräumen …) | ✅ | ✅ | ✅ |
| Grafikkarten-Auslastung | ✅ | ❌ | ⚠️ AMD/Intel, NVIDIA nur mit `nvidia-smi` |
| CPU-Temperatur | ⚠️ nur mit Core Temp | ❌ (macOS gibt sie nur mit Admin-Rechten her) | ✅ ohne Extra-Programm |
| Grafikkarten-Temperatur | ✅ | ❌ | ⚠️ AMD direkt, NVIDIA mit `nvidia-smi` |
| Musik „läuft gerade“ + Mitwippen | ✅ alles, was Windows kennt | ⚠️ nur Spotify und Apple Music | ⚠️ mit `playerctl` |
| Wetter-Look (Sonnenbrille, Schirm, Schnee) | ✅ | ⚠️ Brille und Schirm, kein Schnee | ⚠️ Brille und Schirm, kein Schnee |
| Auf Fenster klettern | ✅ | ❌ | ❌ |
| Gaming-Modus (Vollbild erkennen) | ✅ | ❌ | ❌ |
| Hinterherschauen zur Maus, Durchklicken | ✅ | ✅ | ⚠️ nur X11/XWayland |
| Immer im Vordergrund | ✅ | ✅ | ⚠️ unter GNOME-Wayland nicht immer |
| Symbol in der Taskleiste / Menüleiste | ✅ | ✅ | ⚠️ GNOME braucht AppIndicator |
| Mit dem System starten | ✅ | ✅ | ✅ |
| Selbst-Update | ✅ | ✅ | ✅ |
| Wetter, Claude-Hilfe | ✅ | ✅ | ✅ |

## Was Piri schon kann

- **Flüssige Animationen:** Laufen mit 4 Bildern (die Mütze wippt mit). Beim Einschlafen wird Piri müde, gähnt
  und reibt sich die Augen, beim Aufwachen streckt er sich. Steht er länger rum, kratzt er sich am Kopf, schaut sich
  um oder spielt mit seiner Laterne. Beim Landen wird er kurz platt und federt zurück. Das Laternenlicht flackert
  und ist abends (19–7 Uhr) etwas heller. Kostet praktisch keine Leistung: jedes Bild wird nur einmal berechnet,
  beim Zocken ist die Animation ganz aus.
- **Wetter-Look:** Bei Sonne (tagsüber) trägt Piri eine Sonnenbrille, bei Regen hält er einen Schirm und es tröpfelt,
  bei Schnee rieseln Flocken und bleiben unten liegen (tauen später wieder). Zum Ausprobieren:
  Rechtsklick → „Wetter-Look testen“.
- **Auf Fenster klettern:** Ab und zu springt Piri auf ein Fenster auf seinem Bildschirm und läuft auf der Kante herum.
  Nur wenn über dem Fenster genug Platz ist, damit die PC-Anzeige sichtbar bleibt; maximierte oder verdeckte Fenster
  lässt er in Ruhe. Wird das Fenster verschoben, fährt er mit; wird es zugemacht, fällt er runter. Klick = runterspringen.
  Abschalten: Rechtsklick → „Auf Fenster klettern“ (Einstellung `ClimbWindows`).

- Pixelart-Figur mit Lauf-, Blinzel- und Schlaf-Animation (schläft auf einem Kissen)
- Uhrzeit dauerhaft auf Piris Bauch
- Zeigt über sich dauerhaft CPU, RAM, GPU und freien SSD-Platz (Balken werden bei über 90 % rot)
- Läuft ganz unten am Rand des Zweitbildschirms hin und her (für automatisch ausgeblendete Taskleiste; ohne Zweitbildschirm: Hauptbildschirm)
- Sagt jede volle und halbe Stunde die Uhrzeit in einer Sprechblase
- Linksklick: Piri sagt etwas · Rechtsklick: Menü (Uhrzeit, Schlafen, Beenden)
- Zeigt CPU- und GPU-Temperatur. Die CPU-Temperatur liest Piri bei **Core Temp** mit (einfach Core Temp laufen lassen, kein Admin nötig)
- Macht Vorschläge mit **Ja/Nein**-Knöpfen, z. B.:
  - RAM fast voll → großes Programm sanft schließen (wie Klick aufs X, kein Abschießen)
  - Programm zieht über eine Minute lang mehr als 50 % CPU → schließen?
  - SSD unter 10 % frei → Datenträgerbereinigung öffnen?
  - Temp-Ordner über 2 GB → Dateien älter als 2 Tage löschen?
  - CPU ab 90 °C / GPU ab 85 °C → Warnung
- „Nein“ = 3 Stunden Ruhe für diesen Vorschlag; keine Antwort nach 60 s = es passiert nichts
- Windows-Systemprogramme, Virenschutz und Piri selbst werden nie vorgeschlagen
- Jede ausgeführte Aktion steht in `%LOCALAPPDATA%\Piri\aktionen.log`
- **Musik:** zeigt, was gerade läuft (Spotify bevorzugt), und wippt im Stehen im Takt mit
- **Wetter:** aktuelles Wetter für deine Stadt (Open-Meteo, kein Konto nötig)
- **Durst:** alle 2 Stunden wird Piri durstig. Trink selbst was und klick „Glas geben“ (oder auf Piri). Die Gläser von heute stehen neben 💧
- **Frag Piri** (Rechtsklick): Uhrzeit, Wetter, PC, Musik beantwortet er selbst. Bei schwierigen Fragen fragt er erst, ob er Claude um Hilfe bitten darf
- Ohne Musik macht Piri zwischendurch Nickerchen auf seinem Kissen und steht von selbst wieder auf (Klick weckt ihn)
- **Anfassen:** Piri mit gedrückter linker Maustaste hochheben und woanders hinziehen. Loslassen: Er fällt runter und hüpft einmal
- **Hinterherschauen:** Ist die Maus in der Nähe, dreht Piri sich zu ihr und schaut hoch. Ganz nah bleibt er stehen
- **Outfits:** Jedes Glas Wasser gibt einen ⭐ (höchstens eins alle 30 Minuten). Bei 3/6/10/15 Sternen schaltet Piri Weihnachtsmütze, Kopfhörer, Krone und Partyhut frei (Rechtsklick → Outfit)

  ![Outfits](docs/piri-outfits.png)
- **Nacht-Modus:** Zwischen 1 und 5 Uhr ist Piri müde, läuft langsamer, döst öfter und erinnert dich alle 30 Minuten ans Schlafengehen
- **Gaming-Modus:** Läuft ein Spiel im Vollbild (Browser und Videoplayer wie YouTube oder VLC zählen nicht), hält Piri still, zeigt nur noch eine Zeile (CPU, GPU, RAM, Temperaturen) und pausiert Animation, Prozess-Scans, Musik- und Wetterabfrage. Hitzewarnungen bleiben an
- **Eigene Skins:** Rechtsklick → Skin → „Skin-Ordner öffnen“. Dort liegen Vorlage, leeres Blatt, Anleitung und ein Beispiel-Ordner `MeinSkin`. Ein Skin ist ein PNG mit 4 x 4 Feldern (Standard 160 x 160), freiwillig 4 x 7 mit den neuen Bewegungen (160 x 280); Details in `LIESMICH.txt` im Ordner. Mitgeliefert: der Skin **Lumi**, eine kleine Elfen-Magierin (`tools/draw_lumi.py`), und **Funke**, ein kleiner Drache, der hin und her fliegt, landet und auf einem Goldhaufen schläft (`tools/draw_funke.py`). Mit `"flying": true` in der skin.json fliegt jeder Skin statt zu laufen.

  ![Skin-Anleitung](docs/skin-anleitung.png)
- **Autostart:** Rechtsklick → „Mit Windows starten“
- Stiehlt nie den Fokus

## Einstellungen

Rechtsklick auf Piri → „Einstellungen öffnen“ (`%LOCALAPPDATA%\Piri\settings.json`):

- `City` – Stadt fürs Wetter (Standard: Berlin)
- `ThirstMinutes` – wie oft Piri Durst bekommt (Standard: 120)
- `DrinkCooldownMinutes` – Mindestabstand zwischen zwei Gläsern bzw. Sternen (Standard: 30)
- `AutoGameMode` – Gaming-Modus automatisch (Standard: an)
- `NoGameModePrograms` – Programme, die im Vollbild keinen Gaming-Modus auslösen (Browser, Videoplayer …). Eigene einfach dazuschreiben
- `NightReminder` – nachts ans Schlafen erinnern (Standard: an)
- `ClimbWindows` – ab und zu auf Fenster klettern (Standard: an)
- `CheckForUpdates` – nach neuen Versionen schauen (Standard: an; installiert wird nur nach „Updaten“)
- `AnthropicApiKey` – nur für die Claude-Hilfe. Alternativ `ant auth login` ausführen oder die Umgebungsvariable `ANTHROPIC_API_KEY` setzen; dann bleibt das Feld leer.

Danach Piri neu starten.

## Grundregel

Piri macht **nie** etwas an deinem PC ohne deine ausdrückliche Bestätigung. Er macht nur Vorschläge.

## Plan

1. ✅ Repo, Pipeline, Grundgerüst
2. ✅ Pixelart-Figur + PC-Anzeige (weitere Animationen wie Durst/Trinken/Mitwippen folgen mit den Extras)

3. ✅ PC-Überwachung mit Vorschlägen + Bestätigung
4. ✅ Extras: Musik, Wetter, Trink-Erinnerung, Claude-Hilfe auf Nachfrage

## Aufbau

- `src/Piri` – die Windows-App (C#, .NET 8, WPF)
- `tools/make_icon.py` – baut `src/Piri/piri.ico` (Exe- und Tray-Icon) aus Piris Pixelart
- `src/Piri.Core` – Logik ohne Fenster (testbar auf jedem System)
- `src/Piri.Desktop` – die eigene Mac/Linux-Version (C#, .NET 8, Avalonia)
- `tests/Piri.Core.Tests` – Tests der Logik (laufen auf Windows, Mac und Linux)
- `tests/Piri.Desktop.Tests` – Tests der Mac/Linux-Version (PC-Werte, Updates)
- `.github/workflows/ci.yml` – baut, testet und veröffentlicht bei jedem Push auf `main` ein Release `v0.2.<Laufnummer>` mit Downloads für Windows, Mac und Linux, das Piris Update-Suche findet
