# TombTrail – Schreibregeln für Spieltexte

> Stand 2026-11-28. Gilt für alles, was der Spieler liest: Dialoge, Brief, Gegenstandsbeschreibungen, Logzeilen,
> Epilog. Grundlage ist Abschnitt 10 der Hintergrundgeschichte (Vault: `10 Projekte/Privat/TombTrail/Doku/`).
> Der Textcheck `TX0` des Testfahrers liest diese Datei und prüft alle Dialog-Assets unter `Assets/Dialogues/`.

Die Spieltexte sind **Englisch**, diese Anleitung ist Deutsch.

## 1. Länge

- **Dialogzeile: 6 bis 16 Wörter.** Eine Zeile ist ein Satz oder eine kurze Satzgruppe (Zeilenumbruch im Knoten trennt
  Zeilen). Ein Knoten hat meist ein bis drei Zeilen. `TX0` zählt je Zeile (an Leerzeichen getrennt, ein Platzhalter
  wie `{knight}` zählt als ein Wort).
- Antworten des Spielers sind kurz (ein bis fünf Wörter, höchstens ein Satz), sie zählen nicht zur Zeilenregel.
- Beschreibungen von Gegenständen: ein bis zwei Sätze. Logmeldungen: eine Zeile.
- Ältere Dialoge (`ParcelDelivery`, `RingQuest`, `RingQuestOpenWorld`) melden die Zeilenregel nur als Hinweis,
  sie bleiben unverändert.

## 2. Ton

- **Konkret statt episch:** Blei, Asche, Zinsen, Kerben, nasse Wolle. Nie *evil, darkness, ancient power, chosen one, epic*.
- **Das Grauen steckt in der Verwaltung.** Das Amt spricht in Posten (*„Item: one widow, unsealed.“*). Der Schrecken
  kommt aus Gebühren und Folgen, nicht aus Blut.
- **Andeuten statt ausmalen.** Gewalt kurz und als Folge. Keine sexualisierte Gewalt. Kinder nie als Opfer, in Bild oder
  Text, höchstens als Lücke (ein leeres Bett, ein kleiner Ring).
- **Keine Ironie, keine modernen Wörter.** Trockener Galgenhumor der Dorfleute ist erlaubt.
- **Namen** kurz, englisch klingend, erdig. Kirchliche Wörter nur beim Amt.
- Das Amt klingt wie ein Formular, die Dorfleute wie Leute, die müde sind und leise reden.

Beispielzeilen aus der Hintergrundgeschichte:

- *Gegenstand:* „Silver, still warm. A drop of lead is set inside, like a tear that would not fall.“
- *Log:* „The bat drinks from the ring. Its eyes turn the colour of a bruise.“
- *Dialog:* „Name, number, ring. Without the ring, you are a rumour.“

## 3. Begriffe

| Wort im Spiel | Bedeutung, Schreibweise |
|---|---|
| *pledged knight* | die Spielfigur; nie „hero“, „adventurer“, „champion“. Als Anrede reicht *plume* (der rote Federbusch). |
| *marks* | die Währung und die Schuld. Immer Plural, klein: „ten marks“. Nie „gold“, „coins“, „money“. |
| *the Office* | das Amt der Letzten Ruhe (*the Office of Final Rest*). Immer mit großem *O*. Nie „the Church“, „the Guild“. |
| *the Ledger* / *a ledger* | das Große Buch des Amts; ein einzelnes Buch der Zähler ist *a ledger*. |
| *the Seam* | der Alte Stollen (*the Old Seam*), kurz *the Seam*. |
| *the Lifting* | die Hebung alle sieben Jahre. |
| *the Shroud* | der Nebel, der die Toten trägt. |
| *tithe*, *seal*, *count ring*, *rest ring* | Zehnt, Siegel, Zählring, Ruhering. |
| *reeve* | Vogt. Kleingeschrieben, vor dem Namen als *the reeve*. |
| *Tallyman* | Gegner in der Niederkapelle; im Spiel mit großem *T*. |

## 4. Namen

Tarnwick (Dorf), Hangwood (Wald im Norden), Leadmere (See im Süden), Lanthorn (Stadt an der Zehntstraße), the Tithe Road
(Volksname: *the Tomb Trail*), the Old Seam, the Low Chapel, the Bonehouse (Zählername des Stollens).

Figuren: **Oswin Tallow** (Vogt von Tarnwick), **Elsbet** (seine tote Frau), **Fenn** (Bleigänger), **Wenna Rook**
(Kräuterfrau, Händlerin), **Bram Coldwell** (Schmied), **Tamsin Hale** (Spinnerin, zählt die Ritter), **the Tallyman**
(Gegner in der Niederkapelle).

Neue Namen: kurz (ein bis zwei Silben beim Vornamen), erdig, englisch, kein Name, der schon in der Liste steht.

## 5. Platzhalter

- `{knight}` im Dialogtext wird im Dialogfenster durch die Ordnungszahl des Ritters ersetzt (*ninth*). Nur dort, wo ein
  Zähler spricht.

## 6. Verbotsliste

Wörter, die im Spieltext nicht vorkommen (ganze Wörter, Groß-/Kleinschreibung egal, auch als Teil einer Wendung wie
*ancient power*). `TX0` liest diesen Block; neue Wörter hier eintragen, durch Komma getrennt.

```forbidden
evil, darkness, ancient power, chosen one, epic, destiny, hero, heroes, adventurer, okay, ok, hello, hey, cool, awesome, guys, child, children, kid, kids, gold, coins
```

## 7. Ablauf für neue Texte

1. Zeilen schreiben, Wörter je Zeile zählen (6 bis 16).
2. Begriffe und Namen gegen die Tabellen prüfen.
3. Testfahrer: `AGENT_ONLY=TX0 run-locked.sh AgentPlaytest.Run <log> noquit` (prüft alle Dialoge, meldet die älteren als Hinweis).
4. Luke nimmt neue Texte ab, bevor sie in den Hauptzweig gehen.

## 8. Fähigkeitstexte

- Gilt für `AbilityDefinition.description` unter `Assets/Abilities/` (Fenster, Leiste, Hover). **7 bis 15 Wörter**, meist
  zwei kurze Sätze: der erste setzt das Bild, der zweite die Folge. `TX0` zählt wie bei Dialogen (an Leerzeichen getrennt)
  und prüft die Verbotsliste aus Abschnitt 6, auch im `displayName`; `displayName` und Icon dürfen nicht fehlen.
- Der Ton ist der von Abschnitt 2: Das Amt, der Hof, der Feldscher, Verwaltung statt Heldentum. Die Zahlen (Schaden,
  Heilung, Abklingzeit) stehen nicht im Text, das Fenster zeigt sie unter dem Text aus den Werten der Fähigkeit.
- Namen der Fähigkeiten: zwei bis drei englische Wörter, groß geschrieben (*Hilt Strike*, *Not Yet Written Off*).
- Beispiele aus dem Plan:
  - *Brace:* „Raise the guard before they reach you. The next blow finds only steel.“ (13)
  - *Prompt Collection:* „A blow that misses you is a debt. Collect it at once.“ (12)
  - *Field Dressing:* „Lint, spirit and a hard knot. The bleeding stops. The debt does not.“ (13)
  - *Not Yet Written Off:* „The Office has not written you off. Not yet, not today.“ (11)
