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

## 2026-12-01 — #1276 #358 rychlejší přísun stropu; rotace deníku — desktop RDT-PC, Claude Code

Hotovo: přísun (modré kroky) jde po dvou krocích na jedno uvolnění a dvojnásobnou rychlostí (`FEED_STEPS_A_RELEASE`), takže zvuk, záblesk i vlna drží svůj rytmus a sloup je dole za polovinu času (12 pater: 3,1 s místo 6,3). Červený krok je beze změny. Deník: říjen a listopad přesunuty do archivu (listopadová rotace se nikdy neudělala).

Majitel (dohrál všechny vysoké levely Hor): snižování stropu je teď dobré, kameru měnit nechce, hudba zněla dobře, power-upy užitečné; přísun „o trochu rychlejší, občas jsem čekal“. K rozhoupání: „chceme, aby byla fyzika vidět, to je jádro hry“.

⚠ Rozhoupání po posuvu není vada, kterou je třeba tlumit. Změřeno: 3× je 2,1 s (zhoupnutí 0,45), 4× 1,6 s.

Otevřené: #1278 (jak přebarvovat levely na délku) čeká na majitelovo zahrání tří kopií Cat.
