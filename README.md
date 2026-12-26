# Fünfi

Kleine Windows-App für die 5-Minuten-Regel. Fünfi sitzt im Infobereich und schlägt ab und zu vor, 5 Minuten etwas anderes zu machen: aufräumen, putzen, bewegen, Papierkram, Kopf sortieren. Danach darf man immer aufhören. Gedacht für alle, denen das Anfangen schwerfällt, besonders mit ADHS.

![Vorschau: Anstupser-Karte und laufendes Dehnprogramm in 12 Schritten](docs/vorschau.png)

## Installation

Keine Installation nötig. Voraussetzung ist das .NET Framework 4.8, das in Windows 10 und 11 enthalten ist.

- **Fertige exe:** unter [Releases](../../releases) herunterladen, in einen eigenen Ordner legen und starten.
- **Selbst bauen:** Repository herunterladen und `build.cmd` ausführen. Das Skript nutzt den C#-Compiler, den Windows mit dem .NET Framework mitbringt, und erzeugt `Fuenfi.exe`.

Beim ersten Start trägt sich Fünfi in den Autostart ein (abschaltbar in den Einstellungen). Startet man die exe erneut, während Fünfi läuft, übernimmt die neue Instanz (praktisch nach einem Update).

| Aktion | Wirkung |
|---|---|
| Linksklick auf Fünfi oder **Strg+Alt+5** | Vorschlag jetzt |
| **Strg+Alt+F** | „Fels in der Brandung“ (lautlos, auch im Meeting) |
| Rechtsklick auf Fünfi | Status, 30 Sekunden zappeln, Pause, Menü, Einstellungen, Verlauf, Beenden |

## Wann Fünfi anstupst

| Auslöser | Standard | Logik |
|---|---|---|
| Aktive PC-Zeit | etwa alle 50 Min. (±20 % Zufall) | Gezählt wird nur Zeit mit Maus oder Tastatur. Wer 5 Min. weg war, hatte Pause; der Zähler beginnt neu. |
| Guter Moment | bis zu 10 Min. warten | Ist es so weit, wartet Fünfi auf einen Programmwechsel oder eine kurze Denkpause (15–60 s ohne Eingabe). |
| Meeting-Ende | Mikrofon ≥ 10 Min. an | Kurz nach dem Gespräch, mit Vorliebe für Bewegung. Programme, die das Mikrofon dauerhaft offen halten (voreingestellt: OBS, Voicemeeter, NVIDIA Broadcast), zählen nicht. |
| Ablenkung | 12 Min. am Stück | Fenstertitel enthält etwa YouTube, Reddit, Netflix. Abstecher unter 30 s zählen nicht als Unterbrechung. |
| Unruhe | ≥ 20 Fensterwechsel in 2 Min. | Bietet 30 Sekunden Mikrobewegung oder den Fels an. |

**Still** bleibt Fünfi bei Vollbild, Präsentation, gesperrtem Bildschirm, laufendem Mikrofon, in der Ruhezeit (21–8 Uhr), wenn niemand am PC ist, nach 8 Anstupsern pro Tag und innerhalb von 30 Min. nach dem letzten.

## Karte und Session

- Die Karte erscheint unten rechts, ohne den Fokus zu nehmen. Text, Farbe und Gesichtsausdruck wechseln jedes Mal.
- **Los** startet die Session, **Würfeln** zieht eine andere Idee, ein Klick auf den Vorschlag zeigt fünf Alternativen aus verschiedenen Kategorien (nie die ganze Liste). **Später:** in 15 Min., in einer Stunde oder heute nicht mehr.
- Ignoriert? Nach 90 s wackelt Fünfi einmal, nach 4 Min. verschwindet die Karte ohne Vorwurf.
- Die Session zeigt einen Ring-Countdown und endet mit einem sanften Gong. Start, Teilschritte und Ende werden angesagt, auf Wunsch mit natürlicher Stimme (siehe unten).
- **Lesezeichen:** vor dem Aufstehen notieren, wo man am PC war; Fünfi zeigt es bei der Rückkehr.
- Am Ende: zurück an den PC, +5 Minuten oder ohne Uhr weiter.

## Das 5-Minuten-Menü

Rund 50 Ideen in acht Kategorien, frei bearbeitbar (Einstellungen oder `Daten\menue.txt`):

```
Kategorie | Idee | erster Mini-Schritt | Sekunden (optional) | Regeln (optional)
Putzen | Fenster im Bad putzen | Eimer holen
Aufräumen | 5-Dinge-Runde | Müll > Geschirr > Wäsche > Dinge mit Platz > Dinge ohne Platz
#aus: Bewegung | Kurze Gassirunde | Leine holen
```

Mehrteilige Ideen laufen als **angeleitete Schrittfolge**: Schritte mit `>` trennen, je Schritt `Titel: Anleitung (25 s)`. Fünfi zeigt den aktuellen Schritt mit Anleitung, Restzeit und Vorschau auf den nächsten und sagt jeden Wechsel an. Schritte ohne Sekundenangabe teilen sich die Session-Dauer. Beispiel aus dem Standard-Menü:

```
Bewegung | Dehnen: Nacken, Schultern, Rücken, Hüfte | Nacken rechts: Kopf langsam zur rechten Schulter neigen … (25 s) > Nacken links: … (25 s) > … > Ausschütteln: … (25 s)
```

Dieses Dehnprogramm hat 12 Schritte mit festen Haltezeiten, jede Seite einzeln, zusammen 5 Minuten. Die Auswahl ist gewichtet: nach Meetings eher Bewegung, bei Ablenkung eher Aufräumen und Papierkram, abends kaum Putzen. Was in den letzten 20 Stunden dran war, kommt seltener.

## Ansagen im Takt

Übungen mit Wiederholungen bekommen einen Takt in geschweiften Klammern im Schritt:

```
Kniebeugen 1: 10-mal, Po nach hinten, Knie über den Füßen {10×: runter 2, # 2} (55 s)
```

- `10×:` Wiederholungen (ohne Angabe bis zum Schrittende), danach Phasen mit Ansage und Sekunden, durch Komma getrennt, Dezimalstellen mit Punkt (`1.5`). `#` wird zur Nummer der Wiederholung: „runter“ … „eins“ … „runter“ … „zwei“.
- Der Takt beginnt, wenn die Ansage des Schritts zu Ende ist. Das Fenster zeigt das aktuelle Wort groß und „3 / 10“.
- Die Ansagen werden beim Start der Session vorbereitet; ist eine noch nicht fertig oder sind Ansagen aus, tickt Fünfi im Takt. Abschaltbar unter Einstellungen → Erinnerungen → „Takt ansagen“.
- Vorbelegt für Atmen (4 s ein, 6 s aus), Schultern kreisen, Strecken, Kniebeugen, Wadenheben, das Aufwärmen bei Wandsitz und Plank sowie sechs Zappel-Übungen. Beim Update auf 1.4 werden nur unveränderte Standard-Ideen umgestellt.

## Stimme

Fünfi spricht mit einer neuronalen Stimme von [Piper](https://github.com/rhasspy/piper), die lokal auf dem PC läuft, oder mit einer Windows-Stimme.

- Einstellungen → Erinnerungen → **Natürliche Stimme laden**: holt Piper (GitHub, 22 MB) und die Stimme Thorsten (Hugging Face, 63 MB, CC0) in den Ordner `Stimmen` neben `Fuenfi.exe`. Das ist der einzige Netzzugriff der App und passiert nur auf Klick.
- Weitere deutsche Piper-Stimmen als `.onnx` mit `.onnx.json` in `Stimmen` legen, etwa `de_DE-thorsten-high` (beste Qualität, langsamer), `de_DE-thorsten_emotional-medium` (gut gelaunt, flüsternd …), `de_DE-kerstin-low`, `de_DE-ramona-low`. Auswahl, Tempo und **Probehören** in den Einstellungen.
- Erzeugte Sätze landen in `Daten\stimme-cache` (höchstens 600 Dateien); die Ansagen einer Session werden beim Start vorbereitet.
- Piper braucht die Microsoft Visual C++ Laufzeit (x64), die auf den meisten PCs vorhanden ist. Fehlt sie oder scheitert Piper, spricht Fünfi mit der Windows-Stimme weiter.

## Training mit Rhythmus

Ideen können Regeln bekommen (5. Feld in `menue.txt` oder im Dialog „Idee bearbeiten“):

```
Training | Wandsitz | Aufwärmen: … (40 s) > Satz 1: Rücken an die Wand … (H) > Pause: … (60 s) > Satz 2: … (H) > … |  | Abstand=2-3; Gruppe=Beine; Halten=20-60+5
```

- **Abstand=2-3:** frühestens nach 2, spätestens nach 3 Tagen wieder. Am Folgetag schlägt Fünfi die Idee nicht vor (Erholung); ab Tag 2 bevorzugt, am letzten Tag zuerst, tagsüber höchstens alle 2 Stunden.
- **Gruppe=Beine:** Ideen derselben Muskelgruppe teilen sich die Erholung. Wandsitz heute sperrt morgen auch andere Bein-Übungen mit Rhythmus, Plank (Gruppe Rumpf) bleibt frei.
- **Halten=20-60+5:** Schritte mit `(H)` dauern so lange wie die aktuelle Haltezeit: Start 20 s, Ziel 60 s, Stufe 5 s. Nach der Einheit fragt Fünfi „Leicht / Passt / Hart“: leicht +2 Stufen, passt +1, hart bleibt, zweimal hintereinander hart oder abgebrochen −1.
- Während eines Satzes sagt Fünfi „Halbzeit“ (ab 40 s) und „Noch zehn Sekunden“, die letzten drei Sekunden ticken.
- Im Infobereich unter **Training**: Stand je Übung („heute dran“, „Erholung, wieder ab morgen“), direkt starten, „heute/gestern ohne Fünfi erledigt“, Eintrag löschen, Haltezeit fürs nächste Mal festlegen.
- Abgebrochen nach mindestens einem Satz zählt als Trainingstag. Das Tagebuch liegt in `Daten\training.csv`.

Standard sind **Wandsitz** (3 Sätze, Start 20 s) und **Unterarmstütz/Plank** (3 Sätze, Start 15 s, Knie dürfen am Boden bleiben), je alle 2–3 Tage. Der Abstand folgt der üblichen Empfehlung, dieselbe Muskelgruppe nach etwa 48 Stunden wieder zu belasten.

![Training: Karte, Halte-Satz, Bewertung](docs/training.png)

## Ideen dahinter

- **5-Minuten-Regel:** Die Erlaubnis, nach 5 Minuten aufzuhören, senkt die Startschwelle. Unterbrochene Aufgaben werden überwiegend wieder aufgenommen (Ovsiankina-Effekt; Meta-Analyse Ghibellini & Meier 2025). Einen Gedächtnisvorteil unerledigter Aufgaben (Zeigarnik-Effekt) bestätigt dieselbe Analyse nicht.
- **Anläufe statt Serien:** Gezählt wird jeder Start, auch ein Abbruch. Serien, die reißen und Scham auslösen können, gibt es bewusst nicht.
- **Mikropausen** bis 10 Minuten steigern Energie und senken Ermüdung (kleiner Effekt; Albulescu et al. 2022, PLOS ONE).
- **Gute Momente:** Hinweise an Arbeitsübergängen frustrieren weniger als sofortige (Iqbal & Bailey).
- **Abwechslung gegen Gewöhnung:** Gleich aussehende Hinweise nutzen sich schnell ab, wechselnde deutlich langsamer (Anderson, Vance et al.).
- **Dezent statt Zwang:** kein Vollbild, keine auffälligen Überspringen-Knöpfe (Erfahrungen aus Sane Break und RSIBreak).
- **Kleine Werkzeuge:** Mikrobewegungen gegen innere Unruhe, „Fels in der Brandung“ (Punkt fixieren, kurz isometrisch anspannen, lösen) bei Reizüberflutung, Erklären wie für ein Kind (angelehnt an die Feynman-Methode) zum Sortieren.
- **Haushalt:** „5 Things“-Methode (KC Davis) und 5-Minuten-Raumrettung (FlyLady).

Fünfi ist kein Medizinprodukt und ersetzt weder Diagnose noch Behandlung.

## Datenschutz

Alles bleibt auf dem PC: keine Telemetrie, Netzzugriff nur beim ausdrücklichen Laden einer Stimme. Fünfi liest die Leerlaufzeit, den Titel des Vordergrundfensters (nur für die Ablenkungs-Stichwörter, nicht gespeichert) und aus dem Windows-Datenschutzprotokoll, welche App gerade das Mikrofon nutzt (keine Audiodaten).

## Dateien

| Datei | Inhalt |
|---|---|
| `src/` | Quellcode (C# 5, Windows Forms, keine externen Bibliotheken) |
| `tests/` | Logiktests der Anstupser-Engine (laufen bei jedem Push in GitHub Actions) |
| `build.cmd` | baut `Fuenfi.exe` mit dem in Windows enthaltenen Compiler |
| `Daten/` | entsteht beim Start neben der exe: `einstellungen.ini`, `menue.txt`, `verlauf.csv`, `training.csv`, `zustand.ini`, `protokoll.txt`, `stimme-cache` |

`Fuenfi.exe --diagnose` schreibt `Daten\diagnose.txt` (was Fünfi auf dem PC erkennt), `Fuenfi.exe --shot <Ordner>` rendert Vorschaubilder.

## Weitere Ansichten

| Fels in der Brandung | Fünfis Stimmungen |
|---|---|
| ![Fels in der Brandung](docs/fels.png) | ![Stimmungen](docs/stimmungen.png) |

![Einstellungen, Seite „Situationen“](docs/einstellungen.png)

## Lizenz

MIT, siehe [LICENSE](LICENSE).
