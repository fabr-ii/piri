# Piri

Piri ist ein kleiner, verschlafener Desktop-Begleiter für Windows. Er läuft auf dem Zweitbildschirm
hin und her, sagt jede halbe Stunde die Uhrzeit an und soll bald den PC überwachen.

> Piri ist eine eigene Figur. Die Stimmung ist von gemütlichen Nachtwesen inspiriert,
> Name, Form und Design sind aber eigenständig.

## Piri starten

1. Auf GitHub oben auf **Actions** klicken und den neuesten grünen Lauf öffnen.
2. Unten unter **Artifacts** `Piri-win-x64` herunterladen und entpacken.
3. `Piri.exe` doppelklicken. Windows SmartScreen fragt evtl. nach: „Weitere Informationen“ → „Trotzdem ausführen“.

Beenden: Rechtsklick auf Piri → „Piri beenden“, oder über das Symbol unten rechts in der Taskleiste.

## Was Piri schon kann

- Läuft am unteren Rand des Zweitbildschirms hin und her (ohne Zweitbildschirm: Hauptbildschirm)
- Sagt jede volle und halbe Stunde die Uhrzeit in einer Sprechblase
- Linksklick: Piri sagt etwas · Rechtsklick: Menü (Uhrzeit, Schlafen, Beenden)
- Blinzelt, atmet und hüpft beim Laufen; stiehlt nie den Fokus

## Grundregel

Piri macht **nie** etwas an deinem PC ohne deine ausdrückliche Bestätigung. Er macht nur Vorschläge.

## Plan

1. ✅ Repo, Pipeline, Grundgerüst
2. Eigene Figur mit Animationen (Laufen, Idle, Schlafen, Durst, Trinken, Mitwippen)
3. PC-Überwachung (CPU, RAM, GPU, Temperaturen, Festplatte) mit Vorschlägen + Bestätigung
4. Extras: Spotify „läuft gerade“, Wetter, Trink-Erinnerung alle 2 h, Claude-Hilfe auf Nachfrage

## Aufbau

- `src/Piri` – die Windows-App (C#, .NET 8, WPF)
- `src/Piri.Core` – Logik ohne Fenster (testbar auf jedem System)
- `tests/Piri.Core.Tests` – Tests
- `.github/workflows/ci.yml` – baut, testet und erstellt `Piri.exe` bei jedem Push; Tags `v*` erzeugen ein Release
