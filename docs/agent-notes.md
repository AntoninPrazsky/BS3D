# Agent notes — sdílený deník

Sdílený deník pro AI agenty pracující na tomhle repu: provozní kronika toho, co se udělalo, co rozhodl majitel, co se ukázalo jako past a co zůstalo ležet, aby se dva agenti nepřeskočili. Nenahrazuje issues ani docs. **Před začátkem práce si přečti poslední zápisy; po dokončení práce přidej vlastní.**

Pravidla:
- **Cizí rozepsanou práci v working tree nikdo nedotýká.** Popiš ji tady a nech ji na rozhodnutí majitele.
- Dokončená práce jde **okamžitě na main** (`CLAUDE.md`): `git merge --no-ff` se zprávou `Merge branch '<větev>': <co dělá> (#NNN)` a větev se hned smaže.
- **Nadpis zápisu má pevný tvar, aby šel najít grepem (#594):** `## YYYY-MM-DD — #NNN <krátký název> — <stroj/agent>`, například `## 2026-09-26 — #598 hash šumu — desktop, Claude Code`. Víc issues: `#598 #599`; bez issue `#none`.
- **Zápis má nejvýš ~150 slov (#839, 2026-10-10)** a drží jen to, k čemu se deník používá:
  - co je hotové (issue, merge),
  - rozhodnutí majitele (`majitel: …`),
  - poučení (⚠) s příznakem,
  - co zůstává (`Otevřené: …`).

  Ověřovací příkazy, rozbory a výčty souborů patří do issue nebo commitu. **Poučení, které je návodem pro práci v určité oblasti, patří do jejího dokumentu v `docs/`**; sem stačí odkaz.
- **Převzetí issue se píše do issue (od 2026-10-03):** štítek `in-progress` a jeden komentář s tím, kdo (stroj a jméno sezení), co míní a kdy. Před začátkem pusť `gh issue list --label in-progress`. Podrobnosti jsou v `CLAUDE.md`, „How work is run“.
- Vizuální změny ověřuj screenshoty (`.claude/skills/screenshot`), ne jen buildem.
- **Deník se rotuje po měsících (#358).** Tady je vždycky jen **aktuální měsíc**; starší zápisy jdou do `docs/agent-notes-archive/YYYY-MM.md`. Rotaci dělá ten, kdo píše první zápis nového měsíce. **Hledá se přes obojí:** `grep -rn "#N" docs/agent-notes.md docs/agent-notes-archive/`.
- **Starší zápisy jsou od #839 zkrácené** na tvar výše. Plné znění všeho do 10. 10. 2026 je v gitu: `git show 0a3271c8:docs/agent-notes.md` pro říjen a `git show 0a3271c8:docs/agent-notes-archive/<měsíc>.md` pro archiv.

---

## 2027-01-02 — #1453 #1451 #1454 #1456 #1405 #1421 #1423 #1444 #1419 #1435 verdikty ze stránky z 30. 12. — desktop (RDT-PC), Claude Code

- Hotovo: majitel odpověděl na všech dvanáct položek a odpovědi jsou opsané na issues. OK a zavřeno: #1453, #1451, #1454, #1456, #1405, #1421, #1423, #1444.
- majitel: #1419 „Raději C“ (žbluňknutí s kapkami); výměna nahrávek běží.
- majitel: #1435 Savana „Vrať“. Slunce, paprsky a kontrast kuliček zůstávají. Stín vegetace na svazích je ostrý a čte se jako tekoucí barva nebo roztažený obrázek. Čistý svah je lepší; stín smí zůstat, jen když vypadá skutečně, podle referencí.
- majitel: sněhová čepice na nakloněných balvanech ano (#1459), lampy na obrubě manéže ano (#1461). Krápníky působí leskle, gumově a rozmazaně: reference a nový vzhled (#1460).
- ⚠ Dvakrát se ptal, z jakého zadání práce na balvanech vzešla. Položka verdiktu má jednou větou říct, odkud se vzala.
- Prosinec je přesunutý do archivu (#358).
- Otevřené: #1419, #1435 a #1460 běží; #1459 a #1461 čekají na kartu.
