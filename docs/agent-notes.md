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

## 2026-12-31 — #1435 Savana: nízké slunce u okraje clusteru a sluneční paprsky — desktop (RDT-PC), Claude Code

- Na mainu (`c9907afb`), jen Savana; čeká na `verdict-eye` (stránka „Verdikty 30. 12.“, položka `savana-slunce`, odpověď může být i „čistý svah“). Slunce 17° na azimutu 194,5, paprsky na High a Ultra, akácie v intru proti slunci.
- ⚠ Náhradní kopule keře pod nízkým sluncem vrhá plochou desku stínu. Žádná kopule listí už do mapy stínů nejde: vrhají chomáče listí (`ClumpCasterMesh`, `SavannaScatter.CastersFor`), ořezané na mapu. Caster musí být celý uvnitř kopule, jinak jí udělá na osvětlené straně šrámy.
- Ultra zlevnila: celý snímek hry 8,8 → 7,5 ms.
- ⚠ Režim záznamu hry odmítne neprázdnou složku; skript pak zkopíroval starý snímek a rozdíl vyšel 0 pixelů. Nulový rozdíl po změně je důvod k podezření.
- Otevřené: ostatní scény z tabulky #1435, po jedné, až majitel posoudí Savanu.

## 2026-12-31 — #1458 Testbed s nepřesným argumentem nic nespustí; přepínače z `alt=` jdou i na řádek — desktop (RDT-PC), Claude Code

- Na mainu (`970a073e`), zavřeno na důkazech. Vychází z pravidla hry (#1280). Důvod: v #1435 se `fardetail=1 shadowmap=8192` mimo `alt=` potichu ignorovaly a cena nízkého slunce na Ultra vyšla +0,36 místo +1,54 ms.
- Nepřesný řádek: `[args] Refused '<argument>': <důvod>` za každou chybu, kód 2, žádné okno. `checkargs` řádek jen zkontroluje (0 nebo 2).
- Dvanáct přepínačů jen pro `alt=` jde psát i na řádek, platí celý běh a `[fps]` je jmenuje (`pins …`).
- ⚠ Jen těch dvanáct se po variantě vrací na hodnotu z řádku. Ostatní uveď ve všech variantách.
- Argumenty jsou řádky tabulky `TestOptions.ARGUMENTS`; `TestbedArgumentsTests` hlídá nový argument bez řádku.
- `python .claude/skills/verify/check-command-lines.py` prožene `checkargs` každý řádek pro Testbed ve skillech, nástrojích a dokumentech (1098, dva byly špatně).
- Skripty se na odmítnutí zastaví (`Tools/RefusedLaunch.ps1`).
- Neověřeno: `screenshot.ps1` neběžel celý (kliká myší).

## 2026-12-30 — #1419 Voda má zase zvuk: nahrané žbluňknutí a jedno šplouchnutí za celý pád — desktop (RDT-PC), Claude Code

- Na mainu (`f33bb5ba`), čeká na ucho majitele (stránka „Verdikty 30. 12.“, položka `voda-splouchnuti`; tichem se neuzavírá). `SplashRule` (`Prazsky.BS3D`) dostane každou kuličku ve vodě a odpoví: žbluňknutí, jedno velké šplouchnutí, nebo nic. Cut na Lamp: 177 kuliček za 11,4 s = 13 žbluňknutí + 1 velké, nejvýš 3 hlasy. Běží na hodinách světa (`_livedSeconds`), pauza pád nerozdělí.
- Pět nahrávek ze Stable Audio (`splash-one-1..4`, `splash-many`), bez syntetické náhrady: chybějící soubor je ticho. B a C jsou v `AI/output/water-splash-1419` (`scripts/put.sh`).
- ⚠ Render stříhej u samotného zvuku, ne u prvního ťuknutí: žbluňknutí chodilo o 170 ms pozdě a test na „nějaký zvuk na začátku“ to pustil.
- ⚠ Small-SFX žádej o celé sekundy: 1,6 s dalo 40 renderů šumu ze 40.
- ⚠ Rychlý `captureaudio` (30 s hry za 15 s) usekl pozdní zvuky, pomalý ne; příčina nedohledaná.
- Nový `InvariantLinesTests` hlídá vnořený řetězec v invariantním řádku logu.

## 2026-12-30 — #1456 Les: balvany na Low a Medium leží ve svahu, pařezy mají patu — desktop (RDT-PC), Claude Code

- Na mainu (`f787260c`), čeká na `verdict-eye` (stránka „Verdikty 30. 12.“, položka `les-balvany`). Balvany usazuje `ForestScatter.SeatRocks` (`ROCK_SHOWS` 0,25), pařezy mají `Foot` 1,0. Spodek přes 0,2 nad zemí: balvany 4 430 z 12 000 → 0, pařezy 1 166 ze 7 000 → 0.
- High a Ultra beze změny: uzavřené kameny jsou kusem v zemi a usazené podle svahu vypadaly, že se skutálí (zkoušeno, vyfoceno).
- Les se sází jednou metodou `ForestBackdrop.Plant`. ⚠ Lampy se plánují před usazením balvanů, jinak se jich pár pohne.
- K posouzení: na prudkém svahu je zdola vidět celý vršek balvanu a působí plošší.
- ⚠ U uzavřeného kamene není výška spodku nad zemí vada; rozhoduje nejnižší bod a snímek.
- ⚠ Čas na procesoru měř, až když nic jiného neběží: vedle jiné práce vyšlo +27 ms, v klidu +16.
- `LevelIdentityCacheTests` jednou spadl v CI na ARM po 30 s, další běhy prošly.

## 2026-12-30 — #1410 Vzdálené stíny: Měsíc vždy, Město jen pod vysokým sluncem — desktop (RDT-PC), Claude Code

- Na mainu (`1bfa04a3`), uzavřeno na důkazech. Měsíc bere celý vrh stínů (`WholeThrow`). Denní Město jen pod sluncem nad 50° (`CitySceneConfig.SHADOW_WHOLE_THROW_MIN_SUN_HEIGHT`): oblohy 11 (levely), 19 a 20. Obloha 1 (48°) a nižší mají mapu jako dřív, Neon City taky.
- Moje rozhodnutí v zastoupení, opřené o cíl majitele (Ultra, 3840x1600, 75 snímků): pod oblohou 13 by celý vrh stál +3,31 ms na mapě 8192.
- ⚠ Medián párového měření nepozná cizí zátěž karty: běh s 32 rušenými cykly ze 45 dal základ 1,84 ms místo 1,15, rozdíl zůstal správný. Před zápisem čísla porovnej okna s klidnou úrovní běhu.
- ⚠ O setinách milisekundy rozhoduje velikost rozdílu a prohozené pořadí variant, ne podíl cyklů se stejným znaménkem.
- ⚠ Snímek z jiného běhu se liší v houpající se kouli a jejím stínu; porovnávej mimo ně.
- Vedlejší nález opravil #1457. Neověřeno: Město v pohybu pod oblohami 19 a 20, přepnutí oblohy přes hranici naživo.

## 2026-12-30 — #1449 Tropický ostrov: kameny u vody leží v písku celým okrajem — desktop (RDT-PC), Claude Code

- Na mainu (`a585f9fa`), uzavřeno na důkazech. Kameny usazuje `GroundSettling.SeatStone` do písku, jak ho kreslí mřížka, s valem ostrova nad ním. Přes 0,2 nad pískem viselo 1 811 z 6 000 (nejvíc 1,11); teď žádný, ani z 60 000. Každý vyčnívá aspoň 0,75 (`ROCK_SHOWS`), ve vodě nad hladinou.
- Jen spustit dolů (`RestHeight`) nestačí: střepy, dva kameny pod vodou, o 255 kolizí méně.
- ⚠ Kámen vytažený do výšky potřebuje normály přes kofaktory: `Palm.fx`, který kameny kreslí, teď bere `CofactorNormal.fxh`.
- `collidercheck` hlásil míč ležící na kameni jako chybu (`sceneseed=154`); teď ho počítá na řádku `on a prop`.
- ⚠ Než uvěříš, že rozbitá verze testem prošla, ověř, že se rozbití do souboru opravdu zapsalo.
- `MeshBuilder.Build(null)` a `new TropicalBackdrop(services)` postaví celou pláž bez grafické karty (`SeatedStonesTests`).
- Z herního pohledu se změnilo asi 0,1 % pixelů, verdikt není potřeba. Neověřeno: telefon, Pi, míč v pohybu na kameni.

## 2026-12-30 — #1457 Testbed: level ze souboru stojí ve městě své scény — desktop (RDT-PC), Claude Code

- Na mainu (`bafa24ca`), uzavřeno na důkazech. `Testbed.LoadLevel` po nastavení scény volá `EnsureCityLayout`. Dřív stál neonový level otevřený ze souboru mezi věžemi denního Města (3634 budov místo 4381) a denní level se `scene=neon` naopak.
- Log po každé přestavbě města píše, které rozložení stojí (`[city] neon layout: …`) a kolik je vybavení střech.
- ⚠ Měření a snímky Neonového města pořízené v Testbedu přes soubor levelu před touto opravou patří dennímu městu: u #1410 tak vyšla změna 1,96 % obrazu místo 0,17 %. Přeměřit, než o něčem rozhodnou.
- Doloženo logy v obou směrech i s opravou vyjmutou; snímek se od `scene=neon` liší jen koulemi v zásobníku.
- Nález z recenze #1410.

## 2026-12-30 — #1454 Louka, Hory a čtyři valy: kameny leží ve svahu celým okrajem v zemi — desktop (RDT-PC), Claude Code

- Na mainu (`cd6edcad`). Kameny Louky (balvany, potok, jezírko, val) a všech pěti valů `IslandBermPlanting` (Hory, Les, Mars, Outback, Tropický ostrov) usazuje `GroundSettling.SeatStone`. 200 osázení: žádný okraj nad zemí (dřív až 1,14), nic nezmizelo, místa, natočení i šířky stejné. Extras opravené zároveň.
- Čeká na oko (`verdict-eye`, stránka „Verdikty 30. 12.“): kameny na příkrém břehu jezírka leží až o 58° šikmo a část je vyšší.
- ⚠ Záplata potoka a jezírka s dálkou hrubne: okraj se drží pod jejím nejnižším a viditelná část nad nejvyšším tvarem ze všech vzdáleností (`DrawnFromAnywhere`, `PATCH_RANGES`).
- ⚠ `Acacia.fx` kreslí i nerovnoměrně zvětšené věci (kužely Vulkánu, polární závěje, kořeny): normála jde přes `CofactorNormal.fxh`.
- ⚠ Cenu stavby scény měřit studenou v novém procesu (Louka +85 ms, Hory +29 ms).
- `new MeadowScatter(null, …)` jde postavit bez grafické karty (`SeatedStonesTests`).
- Otevřené: míče se z nakloněných kamenů skutálejí, ve hře neposouzeno.

## 2026-12-30 — #1451 #1452 Jeskyně: konce krápníků, sloupů a stalagmitů ve skále — desktop (RDT-PC), Claude Code

- Na mainu (`a3734990`). Kořeny krápníků, hlavy sloupů a paty stalagmitů pokračují do skály, dokud v ní není celý koncový kruh, na síti každé kvality (`CavernChamber.SeatFormations`, `CavernDrawnRock`). Ve 200 jeskyních trčelo o víc než 0,5 celkem 667 z 1 000 hlav; teď nic. 195 stalagmitů nad nekresleným dnem je pryč. Zbytek jeskyně je bit po bitu stejný.
- #1452 zavřeno s důkazy. #1451 čeká na oko (`verdict-eye`): kořen pod převisem se obloukem stáčí do stěny.
- Poučení z revize: ptát se jen vrcholů kruhu nestačí, skála mezi nimi vystoupí až o 2; a rovně nahoru od převisu je vzduch, z pahýlu byla tyč 36 jednotek.
- `Length` a `Root` zůstávají vylosované, přidaná část je v `Carry` a `Turn`.
- Paty sloupů se neusazují: jsou 10 až 31 pod hladinou (#1450 je vedlo jako v pořádku).
- Stránka „Verdikty 30. 12.“ (osobní účet): #1453, #1451, znovu #1405, #1421, #1423, #1444.

## 2026-12-30 — #1453 Aurora: balvany a pařezy sedí ve sněhu celým okrajem — desktop (RDT-PC), Claude Code

- Na mainu (`3093ad6f`), čeká na oko majitele (`verdict-eye`). Ve 200 výsadbách trčelo nad sníh o víc než 0,2 celkem 4 576 z 12 000 balvanů (nejhorší 2,40) a 1 376 ze 7 000 pařezů; teď žádný. Zbytek lesa má stejný otisk.
- Balvan se nakloní podle svahu, pak se spustí, a když by ukazoval míň než 0,25, zvedne se nebo povyroste (38 % je vyšších): `GroundSettling.SeatStone`, připravené pro #1449 a #1454. Pařez má patu pod sněhem (`ForestStumpConfig.Foot`).
- ⚠ Usazovat až po upečení závějí: závěj až 1,6 balvan zasype. Test usazení prošel i bez náklonu, dokud se na náklon neptal. Instanční shader otáčí normály kofaktory (#569); staré komentáře tvrdily opak.
- K verdiktu: balvan na svahu 45° má půl sněhové čepice a ve stínu je tmavý.
- Otevřené: Forest má na Low a Medium stejnou vadu: #1456.

## 2026-12-30 — #1450 měření pat ve scénách kampaně — desktop (RDT-PC), Claude Code

- Jen měření, kód beze změny, issue zavřené s důkazy. Sedm scén, 200 losů (Neon City 200 měst); tabulky, snímky a měřidlo jsou v `C:/Users/panrd/AI/output/campaign-feet-sweep-1450` (`sweep.md`, kamery snímků v `logs/cameras.md`).
- Vady podle viditelnosti: Cavern, hlavy sloupů a kořeny krápníků končí ve vzduchu pod klenbou, vidět při hře (#1451); Cavern, stalagmity mimo skálu (#1452); Cavern na Potato, krystaly nad jezerem (#1455, `parked`); Aurora, balvany a pařezy až o 2,37 (#1453); Meadow a Mountains, kameny na svahu (#1454). Desert, Big Top, Neon City a pořadí kreslení vody jsou v pořádku.
- ⚠ Patu na svahu měřit po celém okraji. Měřidlo nesmí při chybějící nakreslené zemi potichu vrátit přesnou výšku. Schválně rozbitý vstup musí rozbít každý měřený druh, ne jen některé. Samotné `RestHeight` by v Auroře schovalo 355 z 12 000 balvanů pod sníh.
- Otevřené: opravy #1451 až #1454; Forest sází stejnou funkcí jako Aurora a změřený není (#1453); světla Big Topu jsou svítící koule bez lampy, otázka na majitele.

## 2026-12-30 — #1448 Tropy: kameny u vody se kreslí před lagunou — desktop (RDT-PC), Claude Code

- Na mainu (`5dd71bb5`), issue zavřené s důkazy. Kameny i s mechem se kreslí před vodou spolu s naplaveným dřevem (`TropicalBackdrop.DrawAtTheWaterline`): kolem kamene je hladina a pata prosvítá pod ní. Osázení, kolize ani stíny se nezměnily.
- Ve 200 osázeních stojí ve vodě 526 z 6 000 kamenů (nejhlubší 1,03); palmy, kořeny, keře ani tráva nikdy, zůstaly po vodě.
- ⚠ Dva snímky z Testbedu se liší i bez změny: kulička v hlavni má při každém spuštění náhodnou barvu (187 bodů v herním pohledu). Bez kontrolní dvojice to vypadá jako chyba změny.
- Blikání jde změřit bez videa: `clock=` po 1/60 s s `clockstill` a počítat body, které se změní tam a zpět. Kruh po kouli s `clockstill` nestárne, na ten nechat hodiny běžet.
- Zbývá: kameny stojí vodorovně na svahu a trčí nad písek (217 z 6 000 o víc než 0,5, nejhorší 1,11): #1449. V pohybu neviděno.

## 2026-12-30 — #1447 Tropy: naplavené dřevo leží na písku a ve vodě pod hladinou — desktop (RDT-PC), Claude Code

- Na mainu (`cd9397cd`), issue zavřené s důkazy. Ve 200 osázeních viselo 707 z 4 040 kusů víc než 0,05 nad pískem (nejhorší 0,68, kus je silný 0,60); po opravě žádný. Zblízka to bylo vidět jasně, z herního pohledu skoro ne.
- Pravidlo pokládání je v jedné kopii, `GroundSettling.LayAlong` (Les, Polární záře, Tropy). Palmy, kameny a tráva se nehnuly.
- Revize našla, že kus ležící ve vodě se maloval celý přes hladinu. Dřevo se teď kreslí před lagunou (`TropicalBackdrop.DrawDriftwood`).
- ⚠ Laguna nepíše hloubku: co v ní stojí a kreslí se po ní, je celé přes vodu. Položit věc na dno nestačí, rozhoduje i pořadí kreslení.
- ⚠ Výchozí osázení bylo mírnější než tři čtvrtiny ostatních; 200 osázení se změří za 6 s.
- Tropy nepoužívá žádný level: hra je ukáže přes `levelfile=` s kopií levelu a `"scene": "tropical"`.
- Zbývá: mechové kameny u vody mají stejnou chybu pořadí (#1448). Dřevo dál nevrhá stín. V pohybu neviděno.

## 2026-12-30 — #1446 Volcano: listnáče u vesnice a řeky od Medium — desktop (RDT-PC), Claude Code

- Na mainu (`f1259102`), issue zavřené s důkazy: 170 listnáčů (40 ve vesnici, 130 u řeky) se kreslí od Medium, stejné modely i místa jako na High. Low, High a Ultra beze změny (High 0 pixelů).
- Cena na Medium (desktop, 3840x1500): herní kamera 0 ms, všech 170 v záběru +0,08 ms, těsně u vesnice +0,25 ms.
- Hlavička `tier-inventory.md` teď vyjmenovává, co začíná až na High bez náhrady: hustší les a podrost v Lese, krátké krápníky v Jeskyni, stébla trávy, světlo a opotřebení. Čteno jako jemnost podle otázky v #1420 (volba B); je to výklad agenta, majitel ho nepotvrdil.
- ⚠ Větu „pravidlo platí všude“ ověřovat proti kódu i počtům: první verze přehlédla 528 stromů v Lese i krápníky.
- ⚠ Krajina sopky za polem nevrhá stín a není pevná na žádném stupni; rozhoduje o ní jen `CountryDrawn`. `TerrainMirror.Volcano` vynechává škváru: paty měřit proti kreslené zemi.
- Zbývá: telefon (začíná na Medium, stromy nově kreslí) neměřen.

## 2026-12-29 — #1445 Polární záře: padlé kmeny leží na svahu — desktop (RDT-PC), Claude Code

- Na mainu (`07a23afa`), issue zavřené s důkazy. Před opravou 11 z 18 kmenů viselo víc než 0,3 nad sněhem (nejhorší 2,57); po opravě z herní vzdálenosti žádný z 3 600 kmenů ve 200 osázeních.
- `ForestScatter.LayLogs` teď pokládá všechny kmeny; `AuroraBackdrop.Plant` je jediné osázení scény, čte ho pozadí i testy. Zbytek lesa je bit po bitu stejný.
- ⚠ Poučení (našla revize): sníh kreslí dvě sítě a jemná končí 180 od kamery. Co stojí dál, musí ležet na té nižší (`LowestDrawn`); jinak 7,6 % kmenů dál viselo, až 0,52. Hra losuje osázení při každém spuštění, takže výchozí osázení jako důkaz nestačí.
- Testy `NoFallenLogHangsOverTheSnow` a `NoFallenLogHangsOverTheGridItsLensSees`, oba viděny selhat. Důkazy: `C:/Users/panrd/AI/output/aurora-logs-1445`.
- Zbývá (Extras, jen změřeno): naplavené dřevo v Tropech visí do 0,20, v jiných osázeních do 0,51 (#1447). Neviděno v pohybu, úvodní záběry nefoceny.

## 2026-12-29 — #1439 souše, kmeny a kamínky od Medium, kmeny v Lese leží — desktop (RDT-PC), Claude Code

- Na mainu (`cc2a3146`): Les na Medium kreslí 16 souší a 26 kmenů, Outback 4 600 červených kamínků (pravidlo z #1420); modely z High, i se stínem. Low beze změny. Cena na Medium (desktop, 3840x1500): Les 4,45 ms před i po, Outback 3,68 → 3,72 ms. Issue zavřené s důkazy.
- O souších rozhoduje jediné místo, `ForestScatter.DeadWoodStands`: kreslení, stíny i kolize.
- Z revize snímků: 13 z 26 kmenů v Lese viselo nad svahem (až 2,65), i na High. `ForestScatter.LayLogs` je pokládá podle kreslené země.
- ⚠ Co leží, se nesmí sázet podle výšky v jediném bodě: na svahu trčí jako prkno.
- ⚠ Les ani Outback nemá žádný level; hra se na nich zkouší přes `levelfile=` s přepsanou scénou.
- Zbývá: listnáče ve Volcano až od High (#1446); kmeny v Polární záři visí podle čísel taky, 11 z 18 (#1445). Neměřeno na telefonu, Pi a APU.

## 2026-12-29 — #1431 celá kampaň přerenderovaná, sedm stránek k poslechu — desktop (RDT-PC), Claude Code

- Hotovo: 175 renderů pro 70 míst (95 s a rezerva 20 s, 4,2 h); všechny skončily samy. Sedm stránek k poslechu, dva kandidáti na místo; odkazy a čísla jsou v komentářích #1431. Čeká se na výběr majitele.
- Čísla dávky jsou v `docs/game-feedback/music-generation.md` (main `9c9c6d27`): 30 renderů končilo useknutě a dostalo další seed, dva odmítl `MusicBake` pro ticho.
- ⚠ `neon-frenchhouse-01` a `-02` mají jedno zadání; se stejnými seedy dostaly stejné nahrávky, přestože to dokument zakazuje. Příznak: stejné délky kandidátů. `masters-1431\tools` teď porovnává otisky a stránku s dvojčaty nepostaví; `-02` má seedy 14321 až 14323.
- `MusicDecodeHeadroomTests` stojí od `2627407c` na `lunar-celesta` (Extras), výběr Pouště ho nerozbije.
- Po výběru: `picks_from_answers.py`, `apply_picks.py`, pečení, `--shipped`, testy, sloučení po kapitolách.
- Neslyšeno: žádná nová skladba ani doznění (#1444).

## 2026-12-29 — #1442 obloha Hor je Mixed — desktop (RDT-PC), Claude Code

- Na mainu (`f7e05ad5`): Hory mají Mixed místo Broken (verdikt majitele „Změnit na Mixed"); slunce, paprsky a předvolby mraků beze změny. Issue zavřené s důkazy.
- Slunce z otevíracího pohledu: 35 → 51 % času (20 h); úvody proti slunci 132 → 186 z 360.
- ⚠ Mraky běží od spuštění hry: pod Mixed je slunce prvních 31 s za mrakem. Na snímek se sluncem `actions=40:level21`, ne level hned po startu.
- ⚠ Dvě hodiny driftu na podíl nestačí (Mixed 38 až 62 %); testy podílu čtou 20 h.
- ⚠ Cizí zátěž karty, která není `Testbed.exe` ani `BS3D.exe` (generování hudby), hlídání procesů nezachytí; pozná se podle rozptylu po sekundách.
- Otevřené: příspěvek na blogu z 19. 11. má staré číslo mraků hor (1,4 ms, teď 0,7); pohyb oblohy nikdo neviděl.

## 2026-12-29 — #1431 #1444 nástroje pro skladbu s koncem, hudba na konci levelu doznívá — desktop (RDT-PC), Claude Code

- Na mainu (`15aa5ffd`): `MusicBake` peče a hlídá dva druhy nahrávky, smyčku a skladbu (`"bake": {"piece": true}` v sidecaru; pravidla v `docs/formats-and-tools/music-bake.md`). Všech 132 dodaných nahrávek je pořád smyčka, bajt po bajtu stejných.
- Hra: při dohrání levelu a prohře pro koule hudba 0,35 s doznívá (`GameMusic.EndTheme`), dřív se utnula. Čeká na ucho: #1444.
- Zkouška: Flash na zadaných 95 s skončil sám ve 14 ze 14 renderů (88 až 95 s). Dávka 140 renderů běží v `C:\Users\panrd\AI\output\masters-1431`.
- ⚠ Render hudby není `Testbed.exe` ani `BS3D.exe`, takže na něj měření ostatních nečekají. `masters-1431\tools\batch.py` proto po dobu renderu drží zástupný `tools\lock\Testbed.exe` a mezi rendery kartu pouští.
- ⚠ Pick: `.ogg` a sidecar do jednoho commitu; `MusicDecodeHeadroomTests` stojí na `ember-punk-01`.
- Otevřené: stránky k poslechu po kapitolách, výběry, pečení. Doznění nikdo neslyšel.

## 2026-12-29 — #1443 obrys na stránce výsledku stojí kolem písmen — desktop (RDT-PC), Claude Code

- Na mainu (`1d489722`), zavřeno na důkazech: `TextBacking` posouvá zpět i obrys `Stroked`, ne jen stín `Blurry`. Obrys kolem písmen měl vlevo / vpravo / nahoře / dole 0 / 4 / 0 / 4 px a má 2 / 2 / 2 / 2 (1080 řádků); drží to `ResultOutlineTests`.
- majitel (29. 12.): „Obrys kolem písmen“.
- ⚠ FontStashSharp 1.5.6 kreslí zvětšený obrysovaný znak od rohu obyčejného (příznak: stín vpravo dole místo obrysu). Obrys skládá ze čtyř posunutých kopií znaku, takže má vykousnuté vnější rohy.
- ⚠ Okno `height=1600` se na tomhle počítači ořízne na 1581 řádků: log píše 3840×1600, PNG má 3840×1581.
- Otevřené: nic. Neběželo na telefonu ani na Pi; obrys 3 px (2160 řádků) je změřený jen mimo hru. Snímky: `C:\Users\panrd\AI\output\result-outline-1443`.

## 2026-12-29 — #1431 #1442 #1429 #1443 odpovědi majitele: celé skladby po 90 s, historie zůstává — desktop (RDT-PC), Claude Code

- majitel (stránka z 28. 12., zkopírováno na issues): #1442 slunce, paprsky i místo OK a obloha Hor má být Mixed (rozpracováno); #1429 OK, zavřeno; #1443 obrys má stát kolem písmen (rozpracováno).
- majitel (#1431): levely kampaně hrají celé skladby, ne smyčky. Všech 70 se vygeneruje znovu v délce asi 90 s, raději delší než kratší; na to, aby hráč slyšel konec, se necílí, dohraná skladba začne znovu. Menu, pauza a starší nahrávky Extras zůstávají smyčky.
- majitel: historie gitu se kvůli nahrazené hudbě nepřepisuje (`docs/repo-conventions.md`, na mainu `4acc854f`). Lokální generování je bez omezení.
- majitel: subagenti běží na modelu levnějším než Fable (Opus nebo Sonnet), ne jen na Sonnetu.
- ACE Music V1 Flash: váhy beze změny od 12. 12., program 0.1.1 → 0.4.3 naší cestě (C++ Vulkan) nic nepřináší; zůstává nainstalovaná verze.
- Otevřené: nástroje pro skladbu s koncem (větev `1431-pieces-tooling`), zkouška a dávka 140 renderů v `C:\Users\panrd\AI\output\masters-1431`, stránky k poslechu.

## 2026-12-28 — #1103 #1442 kontrola Ultra 3840×1500 po paprscích, test vzhledu paprsků — desktop (RDT-PC), Claude Code

- Měření (komentář na #1103): deset levelů sedmi scén na Ultra při 3840 × 1500 vychází 4,4 až 8,8 ms proti hranici 13,33 ms. Od sestavení z 18. 12. (`98e2ef2a`) nejvíc +0,16 ms (Anchor, Aurora), Hory +0,09 až +0,10 ms. Pohled po otevření, bez výstřelu.
- Na mainu (`ca28a4af`): `SunShaftsTests.ASceneSetsItsLookEveryFrame`. Louka, Poušť a Hory sdílejí jeden efekt, takže vzhled paprsků se nastavuje každý snímek.
- ⚠ `fpscap=200` je strop 5,00 ms: Knot a BigTop na něm seděly a rozdíl sestavení ukázal až `fpscap=400`.
- ⚠ `tier-matrix.ps1` kliká na titulek okna. Bez fokusu jde připnutý tier měřit přes `quiet-capture.ps1 -StdOut`; skripty jsou v `C:\Users\panrd\AI\output\ultra-check-2026-12-28`.
- Otevřené: nic. Úvody, menu a hra s výstřely se neměřily.

## 2026-12-28 — #1442 Hory mají vlastní slunce za clusterem a jeho paprsky — desktop (RDT-PC), Claude Code

- Na mainu (`bee944aa`), čeká na oko (`verdict-eye`): slunce Hor stojí 17° / 180° za clusterem pod kupolí 8 na všech kvalitách, paprsky kreslí High a Ultra na počítači (studené stříbro, síla 1,0). Záběr úvodu na štít letí proti slunci, jen když ho mrak nezakryje (`CloudVolumes.SunSeenAhead`, asi 2 úvody z 5); jinak, a na Low, Medium a v telefonu, ze strany arény.
- Paprsky tlumí hromady mraků, ne vrstva pod nimi (`Backdrop.ShaftsPassTheHeaps`); sníh nepíše alfu.
- Cena: +0,08 ms, Ultra Belfry 8,52 → 8,60 ms. Louka a Poušť jsou stejné na pixel.
- ⚠ Záběr laděný na efekt ověř i tam, kde efekt není (nižší kvality, telefon, mrak před sluncem): první dvě minuty po spuštění je slunce vždy volné a snímky to skryjí.
- ⚠ xUnit píše `[FAIL]` na stderr; skript mutací, který čte jen stdout, hlásí „nic neselhalo“.
- Otevřené: verdikt (vzhled, slunce v mezeře Pylonu, místo slunce, obloha Broken nebo Mixed) na stránce z 28. 12.; v menu paprsky vidět nejsou.

## 2026-12-28 — #1429 prskání jisker v Big Topu je suché — desktop (RDT-PC), Claude Code

- Na mainu (`b5009ea8`), čeká na ucho (`verdict-eye`): `CircusShowSynth.RenderJets` skládá osm trysek z ran a spršek krátkých cvaknutí bez tónu, pod nimi nic nezní. `PEAK`, `SPARK_JETS_VOLUME`, délka a fouknutí konfet se nezměnily; v průměru je zvuk o 1 až 3 dB tišší (ticho mezi jiskrami).
- Příčina „bublání vody“: zrnko byl tlumený sinus 700–2600 Hz doznívající 7 ms, tedy bublina, a stálý šum pod ním zaplnil každé ticho.
- ⚠ Místní model CLAP (`C:\Users\panrd\AI\audioscore`) starý zvuk sám označil za bubliny. Hodnotí se soubor na úrovni hry, ne plný buffer, a zvuk laděný podle něj jím není nezávisle ověřený.
- ⚠ Pět ze šesti seedů má v hoření díru; test prochází celé hoření (`docs/game-feedback/sound-effects.md`).
- Otevřené: verdikt; soubory k poslechu v `C:\Users\panrd\AI\output\sparks-1429`; cesta 2 (generativní AI) je rozhodnutí majitele.

## 2026-12-28 — #1413 kouřový běh v CI dokazuje, že výstřel dopadl — desktop (RDT-PC), Claude Code

- Na mainu (`240551a7`), doložené během CI 52324668914: `Tools/game-smoke.ps1` odmítne běh bez řádku `[shotlog] landed` a `-SelfTest` má případ bez `fire=`, který odmítnut být musí. Kód hry se neměnil.
- Na runneru se střílí i dopadá (okno je aktivní): první rána dopadla v 6 bězích ze 6 na obou cestách, druhá může minout, proto stačí jedna.
- Dočasně vložená chyba, která výstřel spolkne, byla odmítnuta na obou cestách; stará brána by ji pustila (exit 0, snímky, fotka).
- ⚠ `fire=`, `padrt=` a `padpress=` běží jen v aktivním okně, i s `nofocuspause`; příznak je exit 0 a žádný `[shotlog]` (`docs/testbed/scripted-input.md`).
- Otevřené: přestavba prvního levelu (#1390) může chtít jiné míření brány.

## 2026-12-28 — #1431 celé skladby místo smyček, krok 1 k poslechu — desktop (RDT-PC), Claude Code

- Hotovo bez změny repozitáře: 70 celých skladeb z `masters-1364`, dvě kopie hry se spouštěči a tabulka v `C:\Users\panrd\AI\output\whole-pieces-1431`; stránka k poslechu (10 nahrávek, databáze `odpovedi`) https://claude.ai/artifact/Cm6vautLorE5zfxRDe57Ea na osobním účtu. Issue má `owner-decision`.
- Zjištění: 12 ze 70 renderů je na 240 s utnutých uprostřed hraní; při návratu na začátek má 22 celých skladeb skok větší než okolí (`neon-electro` 32 % plné škály) a `MusicBake --shipped` z nich odmítne jen tři. Mediány v popisu issue neplatí: smyčka uřízne 38 s ze začátku a 52 s z konce.
- ⚠ U sidecaru s `recut` jsou pozice v `loop_log` relativní k `recut.from_seconds`.
- ⚠ Stránka s databází: `set` přepisuje celý dokument, takže se nic nezapisuje, dokud se nepřečte, co je uložené.
- Otevřené: rozhodnutí majitele; krok 2 až po něm.

## 2026-12-28 — #400 #1413 kontrola sloučení 20.–25. 12. (průchod 25) — desktop (RDT-PC), Claude Code

- Patnáct sloučení bez nezávislého čtení (#1434, #1424, #1441, #1411, #1436, #1427, #1423, #1432, #1433, #1413, #1417, #1440, úvodní pružina #1389) prošli tři čtenáři a tři ověřovatelé: chyba v chování hry žádná.
- Na mainu (`1baf080d`): tři komentáře uvedené na pravdu (pravidlo o úrovních v `QualityLevel` jmenuje obrys scenérie, dva seznamy scén s vlastní oblohou odkazují na `SkyDome.SceneDefault`) a `ClusterStartSwingTests` už nepočítá Whirligig dvakrát.
- ⚠ `Tools/game-smoke.ps1` nikde neověřuje, že výstřel padl, a `fire=` běží jen v aktivním okně: řeší se ve větvi `1413-smoke-proves-a-shot`.
- Ponecháno: `warp` není v `PlayChangingWords` (hráči nepomáhá).
- Otevřené: obrys písma na stránce výsledku roste jen doprava a dolů (FontStashSharp, od #521); čeká na otázku majiteli se snímky před a po.

## 2026-12-25 — #1434 úvod Pouště ukazuje pyramidy hned a z větší dálky — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- Hotovo a na mainu (`d6b2fb79`), čeká na oko: první záběr úvodu má pyramidy v dálce vedle ostrova, pohled na ně je z 590 až 570 jednotek širším objektivem, obě celé.
- majitel: paprsky v Poušti jsou dobré (slunce 17/180, síla 1,1 se nemění); první záběr má pyramidy ukázat, aby další nebyl překvapení, a kamera má být od pyramid dál.
- ⚠ Dál od pyramid to bez ztráty nejde: pravá pyramida přestane krýt kotouč a paprsky zmizí; se sluncem za hranou velké zase světlo padá na pravou (`docs/scenes/desert.md`).
- Mraky v prvních vteřinách úvodu nejsou chyba: je to osmivteřinový přechod oblohy (#411).
- Otevřené: verdikt oka #1434 (stránka https://claude.ai/artifact/Ee3ZkKHbg6wJTaKCRucNxF); zkušební skripty jsou jen v `C:\BS3D-wt\scratch-shafts` na tomto stroji; Hory #1442.

## 2026-12-25 — #1441 #1434 #1433 Scenery jen v dev sestavení, oblast ostrova i nahoru, Poušť podle verdiktu — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- Hotovo a na mainu: řádek Scenery je jen v dev sestavení a kulička, která opustila oblast ostrova (i nahoru nad sklo), se už nepřichytí (`98efff17`, #1441 zavřeno); Poušť má slunce za clusterem a paprsky síly 1,1 (`4881ef22`). #1433 zavřeno na OK majitele.
- majitel: hráč Scenery nikdy nevypíná, sníží Quality (nahrazuje verdikt z #808 i „stavět střechu“ z téhož dne); paprsky v Poušti jsou dobré, úvod má ukázat pyramidy už v prvním záběru a dívat se na ně z větší dálky.
- ⚠ Slunce nikdy na špičku něčeho, co má vypadat pevně: světlo po obou hranách z pyramidy udělalo tvar ze světla (#1442).
- ⚠ Střela odražená od hrany skla vyletí kolmo nahoru a vrátí se „živá“; hranice oblasti se ptá i na směr letu (`IslandArea`).
- Otevřené: úvod Pouště (#1434, větev `1434-desert-intro-sees-the-pyramids`).

## 2026-12-25 — #1433 #1434 #1442 závan za logem, paprsky v Poušti, konec práce na tomto stroji — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- Hotovo a na mainu, čeká na oko: závan za logem je rozmazaný obrys loga (`fe0da087`, #1433); slunce Pouště stojí za špičkou druhé pyramidy a hází paprsky (`d4193a65`, #1434). Hory mají vlastní #1442 s poučením z Pouště.
- majitel: končí práci na tomto stroji a pokračuje z hlavního desktopu. Na tomto stroji nic rozdělaného nezůstává, všechny větve jsou sloučené a smazané.
- ⚠ Paprsky ukáže jedna velká rovná hrana, která kotouč slunce řeže v úvodním pohledu; slunce na volné obloze nedá skoro nic (`docs/scenes/desert.md`).
- ⚠ Scéna určuje výšku i směr slunce na jednom místě: `SkyDome.StatedSun`.
- Otevřené: verdikty oka #1405, #1421, #1422, #1423, #1433, #1434; rozhodnutí #1428, #1437, #1441. Nové položky jsou na stránce https://claude.ai/artifact/Ee3ZkKHbg6wJTaKCRucNxF (pracovní účet, odpovědi v kolekci `odpovedi`); starší na stránce osobního účtu.

## 2026-12-25 — #1389 Harp v sadě, Whirligig a Twine potvrzené — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- Hotovo: Harp je level 57 místo Footbridge (33 ran, sklo po 4), stejný soubor, jaký majitel hrál. Whirligig (30) a Twine (25) po druhém hraní zůstávají, jak jsou.
- **Rozhodnutí majitele, pro všechny levely**: konec levelu nemusí být napínavý, jen nemá být zdlouhavý. Hlídá se `tail` sond (rány na posledních 15 % kuliček, nejvýš 5), ne `quiet`.
- Whirligig se po startu pořád uklidňuje déle než ostatní, ale jako chyba už nepůsobí.
- Otevřené: místa 53, 56, 59 a boss 60 (`Research/Level-Length/bigtop/README.md`), pak pořadí celé kapitoly, první kapitola (#1390) a 0.8.0.

## 2026-12-25 — #1436 #1440 #1432 pruhovaná okna města, testovací slova mimo tabulky, logo na Extras — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- Hotovo a na mainu: bzučení oken Neon City je pryč a číslo věže se bere ve vertex shaderu (`e67a1afe`); běh pod slovem, které mění hru, neposílá nic na tabulky (`a3bed95c`); logo stojí i nad Extras (`5cac42a3`). Všechna tři issues zavřená podle dokladů.
- ⚠ Hodnotu, kterou nese instance a pixel shader by ji zaokrouhloval, zaokrouhli ve vertex shaderu. GTX 1650 SUPER nevrací interpolovanou hodnotu přesně: okna města se kreslila v pruzích dvou věží a s pohybem kamery blikala; RX 6900 XT to neukáže (`docs/scenes/city.md`).
- ⚠ Svět ztrácí čas už pod 40 snímků za sekundu, ne až pod 30 (#1437).
- Otevřené: #1441 (vypnutá Scenery ruší střechu v Cirkuse a Jeskyni, rozhodnutí majitele); #1433 a #1434 rozpracované na větvích `1433-logo-veil-tighter` a `1434-desert-sun-shafts`.
- Stránka s verdikty patří osobnímu účtu majitele; sezení pod jiným účtem ji nepřečte ani neupraví.

## 2026-12-25 — #1389 Harp k zahrání, předání Big Topu na hlavní desktop — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- Hotovo a na mainu: prototyp Harp pro místo 57 (stuha na strunách, 33 kuliček, sklo po 4); `LevelGen --from=<n>` hraje sondami jiné hry, než na kterých se level ladil; nástroje, zadání a tři rozkreslené levely v `Research/Level-Length/bigtop` (README říká, kde navázat).
- ⚠ Nebezpečí mají dělat dvě nebo tři volby, které jde vzít zpět, a nebezpečný řez má být vidět zvenku. Scroll, který to porušil, šel stranou (`levelgen-design-lessons.md`, „A ribbon slung on strings“).
- ⚠ Dva spodní díly Harpu se po startu houpou přes deset vteřin, s úvodní pružinou i bez ní: visí mimo své struny.
- Otevřené: majitel zahraje Harp a znovu Whirligig a Twine s novým rozpočtem; místa 53, 56, 59 a boss 60. Pro 59 je nejslibnější plachta (`saddle`), zatím moc těžká. Pak první kapitola (#1390) a 0.8.0.

## 2026-12-25 — #1405 #1428 #1440 rákosí po celém břehu, šplouchnutí v trychtýři u moře, testovací slova a tabulky — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- Hotovo a na mainu: rákosí po celém bližším břehu rybníka, uprostřed nižší (`3b406746`, #1405 čeká na oko).
- majitel: „Víc i uprostřed“ nahrazuje pravidlo „aspoň 80 % vody a volný střed“; test teď hlídá 48 % vody po usazení kamery, rákosí uprostřed i na koncích a volnou mezeru.
- #1428 ověřeno bez změny kódu: šplouchnutí se v trychtýři u moře kreslí, ale herní kamera do něj nevidí (voda 3,3 jednotky pod okrajem, po 4 s ústí zmizí pod obrazem). Čeká na rozhodnutí majitele.
- ⚠ Od děla se na rybník kouká skoro vodorovně: rostlina vysoká jednu jednotku zakryje celou vodu za sebou (`docs/scenes/meadow.md`).
- ⚠ Na Moři se nehraje žádná ze 140 úrovní; k natočení poslouží kopie úrovně se `"scene": "sea"` přes `levelfile=`.
- Otevřené: #1440 (slova měnící hru neposílají skóre, rozpracováno), #1436, #1432, #1433, #1434 rozpracováno.

## 2026-12-25 — #1405 #1422 #1421 #1420 modrý rybník, větší korunka, hmyz od Medium, pravidlo o živých věcech — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- Hotovo a na mainu: rybník Louky je zpoza děla modrý a korunka šplouchnutí je v něm dvakrát větší (`c07de779`); hmyz Louky se kreslí od Medium a High s Ultra mají u kamery podrobné čmeláky a motýly (`f3bed46b`); pravidlo o živých věcech stojí v dokumentech o úrovních (`ec4e21a6`, #1420 zavřeno).
- majitel: voda „Modřejší“; větší korunka jen v rybníku (nahrazuje stejnou velikost ve všech vodách z #1412); živé věci a předměty nejpozději od Medium, Low si nechává, co má, High přidává jen jemnost.
- ⚠ Hladina viděná pod úhlem 1 až 3 stupně je z poloviny odraz oblohy. Šedla, protože brala průměr spodní části oblohy, ne to, co je nad obzorem nakreslené (`docs/scenes/meadow.md`).
- Otevřené: verdikty oka #1405, #1422, #1421 a čtyři otázky na stránce s verdikty (potok, květiny a motýl na Medium, kamera úvodu); rákosí i uprostřed břehu (#1405, větev `1405-reeds-in-the-middle-too`); Les a Outback podle pravidla (#1439).

## 2026-12-25 — #1427 #1424 #1423 vítr na clusteru zrušen na všech úrovních, pyramidy na Low, stín v menu — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

Na mainu: `95cb0e1d` (#1427, zavřený), `1b87e4e1` (#1424, zavřený), `5e79f349` (#1423, čeká na `verdict-eye`), `4a121051` (pravidlo v dokumentech).

- majitel (24. 12.): „Úroveň grafiky by nikdy neměla ovlivňovat gameplay.“ Vítr na clusteru zrušit všude; jeho návrat se řeší až po 1.0 (#1430, `parked`). Úrovně grafiky: živé věci a drobné předměty nejpozději od Medium, Low zůstává (#1420). Rákosí i uprostřed břehu (#1405). U moře se kamera pádu potápí dál (#1428). Staré názvy v dokumentech nechat.
- `QualityPreset.ClusterWind` není; o větru rozhoduje `SceneWind.ForSession`, zapne ho jen testovací `wind=<n>` (nic neposílá online).
- ⚠ Střela v letu vítr bere, dokument tvrdil opak. ⚠ Pod 30 FPS se svět zpomalí a hodiny bonusu ne (#1437).
- ⚠ Menu se `scene=` nad profilem, který v té scéně nic nehrál, kreslí jen sklo bez clusteru a děla: záměr, ne chyba.

Otevřené: rybník a hmyz Louky (#1405, #1422, #1421), #1429, #1438.

## 2026-12-24 — #1402 #1401 #1405 bledší duha, tišší zvuky oslav, rákosí na bližším břehu — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

Na mainu: `42d5c611` (#1402 čeká na `verdict-eye`, #1401 zavřený s majitelovým OK), `8e7c5ffc` (#1405, rákosí; čeká na `verdict-eye`).

- #1402: otevřená duha o 22 % k bílé (`BEAM_PALE` v `Cavern.fx`), splývající část beze změny; zazvonění o 7 dB, roj o 5 dB tišší. #1401: jiskry a konfety o 5 dB.
- #1405: 5 trsů, 34 rostlin (`NEAR_REED_CLUMPS`). `MeadowNearReedsTests` drží obě strany: aspoň 80 % vody vidět a rákosí na koncích od děla vidět. Víc rákosí znamená snížit tu mez; ptám se majitele (`rakosi-breh`).
- Lekce: první rozmístění prošlo testem „nezakrývá vodu“ a od děla nebylo vidět. Test, který hlídá jen strop, pustí i prázdný výsledek.
- Zvuky nikdo neslyšel, hladiny jsou změřené.

Zbývá: modřejší voda a větší korunka (#1405, #1422), hmyz podle úrovně (#1421), pyramidy na Low (#1424), stín v menu (#1423).

## 2026-12-24 — #1356 #1420 názvy v textech hry, soupis úrovní grafiky — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

Na mainu: `a6321290` (#1356 a #1399, zavřené), `616d88bd` (#1420, kroky 1 a 2).

- #1356: majitel 24. 12. rozhodl „the glass ceiling“, „cannon“, „special balls“, „funnel“. Platí pro texty hráče, web a slovníček; dokumenty a komentáře se hromadně nepřepisují. `PlayerTextNamesTests` stará slova odmítá.
- #1420: co která scéna kreslí na které úrovni, je v `docs/game-shell/tier-inventory.md`. Kdo změní, co úroveň kreslí, mění tabulku ve stejném commitu. Otázka o pravidlu (`urovne-pravidlo`) čeká na majitele.
- Soupis byl čtený z kódu; pět nálezů se pak ověřilo na snímcích a všech pět platilo. Z toho #1424 (pyramidy na Low bez paty, v1.0), #1425 a #1426 (Potato, `parked`).
- Lekce: hra bere `campos=`/`camtarget=` i v capture režimu, takže stejný objektiv jde vyfotit na každé úrovni.

Zbývá: krok 4 z #1420 po odpovědi majitele; #1421 po sloučení rákosí.

## 2026-12-24 — #1389 Twine a Whirligig v sadě, klidnější začátek levelu — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

Na mainu: `ed8d7427` (pružina na začátku levelu) a sloučení větve `1389-promote-twine-whirligig`.

- Majitel oba zahrál a přijal: **Twine** k začátku kapitoly (51 místo Tightrope, 25 kuliček, sklo po 5), **Whirligig** na konec první půlky (54 místo Trapeze, 30/5). Jeho slova jsou na issue a v `levelgen-design-lessons.md`.
- Bedny tím z kampaně odešly a vrátí se po 1.0; mechanismus i testy zůstaly.
- „Zvláštní prohýbání“ Whirligigu po spuštění dělala změkčená pružina startu (#617): část zavěšená stranou od těžiště se přes ni překlápěla. `ClusterStartSwing.TIP_LIMIT` ji drží tužší.
- ⚠ Napětí, jak ho popisuje majitel, sleduje to, kolik her prohraje hráč, který se nedívá na čáru (Twine 6 z 96, Whirligig 18, Maypole 46), líp než počet „close calls“; `--person` toho hráče teď hraje taky.
- Otevřené: těžší levely na 56, 57 a 59, pak 53 a boss 60.

## 2026-12-24 — #1361 #1340 #1406 voda bez zvuku, kamera pádu nad jezerem, slabší paprsky, delší hmyz — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

Na mainu: `fa626e60` (#1361, čeká na `verdict-eye`), `ca328391` (#1340 a #1406, zavřené s majitelovým OK).

- #1361: `WaterSplashSynth` a jeho hlasy jsou pryč, obraz šplouchnutí zůstal. Kamera velkého pádu dostává od hry vodu scény (`DropCinematic`) a v jeskyni drží 13 až 17 jednotek nad hladinou; moře se potápí dál schválně (otázka `more-kamera-padu`).
- #1340: síla paprsků 2,3; objektiv u koruny 2,1 až 2,5 nad zemí. `MeadowCrownGrassTests` drží kopii pravidel z `Blades.fxh` a `Flowers.fxh`: změna trávy tam ho zčervená.
- #1406: záběr na hmyz 3 s, úvod Louky asi 21 s.
- Majitel 24. 12. v 18 h rozhodl šestnáct položek; založeno #1420 až #1423, názvy do slovníčku jsou rozhodnuté (#1356).
- ⚠ Skriptovaný řez mimo capture režim: `aim=11:50:0` shluk mine, `38` ho zasáhne.

Zbývá: po rákosí (#1405) zkontrolovat, že nezakrývá hmyz v záběru 8 až 11 s.

## 2026-12-24 — #1402 #1418 kamera nad jezerem v jeskyni, uložení v editoru — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

Na mainu: `bddd107a` (#1418, zavřeno podle dokladů), `dc0e8543` (#1402, čeká na `verdict-eye`).

- #1402: majitel kameru vrátil (duha skoro nebyla vidět, odraz vůbec). `OpeningLook` má tři pohledy (`Up`, `OverTheStage`, `OverTheLake`), scéně ho přiděluje `CelebrationChoice.Look`. Poloměr 50 je strop: volný vzduch jeskyně končí na 52, paprsky začínají na 56. `CavernCelebration.FADE_FROM` a `LAKE_WAIT` patří k sobě.
- #1418: uložení bez úprav měnilo `LevelIdentity` (jméno podle souboru, celé pole, vypuštěné `"balls": "beach"`). Editor teď drží načtený `Level`; zápis staví `MapEditor/LevelWrite.cs`, přeložený i do testů. MapEditor není v `Game.sln`.
- Majitelovy odpovědi z 24. 12. jsou na issues; #1397 a #1412 zavřené, #1419 založeno (šplouchnutí nemá zvuk).
- ⚠ `result celebrate` kreslí přes stránku HUD rozehraného levelu; je to tak i před změnou, není to regrese.

Zbývá: přepracování #1361, #1340, #1406, #1405 běží; otázka `1418-jmeno-kopie` je na stránce verdiktů.

## 2026-12-24 — #1397 #1401 #1415 #1416 #1417 mezery v menu, jiskry v Big Topu, fanfára, kořeny, LF — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

Na mainu: `237ccca9` (#1401), `123a2b2a` (#1397, jen dokument), `39b5ff55` (#1417), `809b4fae` (#1415), `322a144b` (#1416). #1415, #1416, #1417 zavřené podle dokladů; #1397 a #1401 čekají na `verdict-eye`.

- #1401: výsledková stránka má v Big Topu vlastní pohled přes pódium (`OpeningLook`, `CelebrationChoice.OverTheStage`), jiskry hoří dvakrát.
- #1397: mezery u nejdelšího textu vyšly 29 a 29 px i na snímku, který majitel posuzoval; hra se neměnila, otázka `menu-mezery-1397` je na stránce verdiktů.
- majitel (24. 12.): #1402 oslava v jeskyni vyhovuje, vrátil kameru (duha a její odraz v jezeře nejsou vidět); přepracovává se.
- ⚠ Složku, ze které majitel spouští hru podle stránky verdiktů (`C:\BS3D-wt\docs\…\Release`), nikdy nepřestavovat: `--no-incremental` mu smazal obsah pod běžící hrou. Ověřovat jinde a hotové sestavení tam jen zkopírovat, když z ní žádná hra neběží.
- ⚠ CRLF přepis sledovaného souboru nechá oba `git diff --numstat` prázdné; ukáže ho jen `git status` a `git ls-files --eol`.

Otevřené: #1402 (kamera), #1418 (editor při uložení přejmenuje level), otázka `fanfara-menu` k #1415.

## 2026-12-24 — #1412 #1413 #1414 šplouchnutí v rybníku, CI spouští hru, komentáře k hudbě — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

Na mainu: `79da0c37` (#1412), `01417603` (#1413), `ed8970f9` (#1414). #1413 a #1414 zavřené podle dokladů, #1412 čeká na `verdict-eye` (stránka verdiktů, položky `rybnik-sploucha` a `sploucha-velikost`).

- #1412: rybník na Louce je `SceneWater`, kulička šplouchne a zmizí; potok vodou není (mělký, kulička v něm leží). Na Potato jen zvuk.
- #1413: `Tools/game-smoke.ps1` v `build.yml` spustí hru na WARP na Low a na Potato a odmítne pád; `-SelfTest` mezi self-checky. Popis: „CI starts the Game“ v `docs/build-and-release.md`.
- majitel (24. 12., stránka verdiktů): #1399, #1400, #1404 OK, zavřeno. #1397: 40 % krytí platí, vrátil mezery u nejdelšího textu. #1401: oslava vyhovuje, vrátil kameru (jiskry nejsou vidět).
- ⚠ `[water]` řádky píše hra jen se slovem `logshots`; bez něj log o šplouchnutí mlčí.

Otevřené: běží #1397, #1401 (přepracování), #1415, #1416, #1417.

## 2026-12-24 — #1389 prototyp Twine pro druhou půlku Big Topu; sloupec `quiet` v `--person` — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- Twine (v žádné sadě): dvě propletené visící obruče, teplá a studená, bez třetí barvy. 492 kuliček, 36 skupin, 26 Hz, 31 ran a sklo po 5. Čeká, až ho majitel zahraje; s ním čeká i Whirligig.
- `LevelGen --person` má nový sloupec `quiet`: poslední rány, po kterých u čáry nic nevisí. Přijaté Drape, Maypole a Bellows 1 až 5,5, zahozené Cymbals 12, SafetyNet všech 26. Na to, co majitel nazval uklízením stropu.
- ⚠ Pletenec, který se dotýká, je řetěz: spadne o délku dvou dílů. ⚠ Co leží na skle, zbude na konec. ⚠ I krok skla chce víc sad rozdání: po 4 vypadal lépe na první, na druhé prohrál 8, 8 a 26 z 96 (`levelgen-design-lessons.md`, „Hoops woven that never touch“).
- Otevřené v Big Topu: 51, 53, 56, 57 nebo 59, 60; pořadí celé kapitoly až nakonec.

## 2026-12-24 — #1405 #1406 #1411 rybník na Louce blíž, hmyz u jezírka v úvodu; pád na Potato — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- #1405 na mainu (fe514c8b): rybník 68 od středu ostrova místo 112, hladina -9,15, na terase vybíhající z kopce; zpoza děla je po usazení kamery vidět 87 % hladiny (`MeadowPondViewTests`). Čeká na oko.
- #1406 na mainu (aeaad4ba): v úvodu Louky je místo lavičky záběr s motýly a čmeláky u jezírka (High, Ultra), na Low a Medium samotné jezírko. Čeká na oko.
- #1411 opraveno (3d64c6c1): po paprscích slunce (#1340) padal na Potato každý level, `DrawCeilingGlass` četl `_pipeline`, který tam není.
- ⚠ CI hru sestaví, ale nespouští: pád jen na cestě Potato nechá main zelený. Po změně kreslení ve hře pusť i `potato`.
- ⚠ Některé testy čtou zdroják jako text; i oprava jednoho řádku pak chce celou sadu.
- Otevřené: otázky na stránce verdiktů (barva vody, záběr na Potato, modely hmyzu). Běží #1412 (šplouchnutí v rybníku), #1413 (hra spuštěná v CI), #1414 (komentáře k hudbě).

## 2026-12-24 — #1408 #1409 #1410 celé stíny ke slunci ve čtyřech scénách; hudba se po výhře nevrací — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- #1408 na mainu (7dbeedc9), zavřeno podle snímků: `Backdrop.WholeThrow` mají nově polární záře, les, savana a poušť. Hory řez z žádné kamery hry nemají a zůstaly. Cena při hře: záře +0,35 ms, les +0,33, savana +0,07, poušť 0 (GTX 1650 SUPER, párově). Měsíc a město: #1410, `priority-low`.
- #1409 na mainu (1aa34031), zavřeno podle logu: hudba levelu se po Main Menu a Continue vrací jen k levelu, který se ještě hraje (`LevelPhases.WantsTheme`).
- ⚠ Kořen scratchpadu sdílejí všichni agenti sezení: stejně pojmenovaný `run.sh` jednoho řetězu přepsal druhému běžící skript. Každý řetěz má mít vlastní složku.
- ⚠ Skutečnou výhru skriptem dá malý jednobarevný level přes `levelfile=` s `fire=`; `level=<n> result` závěrečnou chvíli nemá.
- Otevřené: dokud zní fanfára, hraje přes ni smyčka pauzy i menu (nikdo neslyšel, issue není). Běží #1405 a #1406.

## 2026-12-24 — #1340 #1407 paprsky slunce nad Loukou; Continue hraje nahrávku levelu — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- #1340 paprsky na mainu (e4c6ea21), jen High a Ultra: průchod nad hotovým obrazem (`SunShafts`), masku volné oblohy mu předává průchod záře. Pod čistou oblohou nic, od slunce je obraz do pixelu stejný. Cena ke slunci +0,18 až +0,28 ms (Testbed, 1080p). Kontrola opravila řez paprsků u okraje obrazu.
- #1407 na mainu (b92ee433), zavřeno podle logu: nahrávku volí stavba levelu (`RecordingChoice`) a platí, dokud se nepostaví jiný.
- ⚠ Úvod kapitoly hraje první level kapitoly jednou za běh programu; na uloženém postupu nezáleží.
- ⚠ `actions=` běh samo neukončí, to dělá `quitconfirm=<s>:quit`.
- Otevřené: #1340 čeká na verdikt (stránka má 19 položek); paprsky přímo mezi stébly v úvodu nejsou, chtělo by to jinou dráhu kamery; Ultra změří majitel. Nezopakováno: pauza, Main Menu a Continue během závěru po výhře možná znovu spustí hudbu. Běží #1408, #1405 a #1406.

## 2026-12-24 — #1389 prototyp Whirligig pro místo 54; `pressure=` ve hře — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- Whirligig (v žádné sadě): čtyři pruhované plachty kolem prázdného středu, každá visí na skle zlatým lemem a bílým lanem. 600 kuliček, 36 skupin, 24 Hz, 33 ran a sklo po 5. Čeká, až ho majitel zahraje.
- Hra bere k `levelfile=` argument `pressure=<rány>,<krok>`: prototyp se hraje pod svým rozpočtem, ne pod vypůjčeným od položky sady. Nic neodesílá.
- ⚠ Díl spadne o svou délku z místa, kde je ještě držený: dlouhé věci držet na skle oběma konci. ⚠ Zkoušet i třetí řez, dvojice nestačí. ⚠ Soudit na rozdáních, na kterých se neladilo (`levelgen-design-lessons.md`, „Sails hung by both ends“).
- Otevřené: Twine (pletenec z obručí) je z návrhů nejhezčí, ale neférový; po opravě na jiné místo kapitoly.

## 2026-12-24 — #1402 #1361 oslava v jeskyni; kulička ve vodě šplouchne — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- #1402 na mainu (3c3c6a28): výhru v jeskyni slaví záblesk krystalů, hranolové paprsky po břehu a roj světlušek, se zvonkem a třepotem místo zvuků ohňostroje. Která scéna slaví sama, říká `SceneCatalog.CelebratesItself`; Potato a vypnutá Scenery mají dál ohňostroj.
- #1361 na mainu (5312babb), majitel (23. 12.): kulička ve vodě šplouchne a zmizí pod hladinou, stejně v moři, laguně i v jezeře jeskyně. Voda pro kuličku nemá dno.
- ⚠ Level si scénu jmenuje sám: `scene=` s `level=` scénu nezmění, drží jen menu. Moře se při hře vybere v pauze na řádku Scene.
- ⚠ Na čistém `userdata=` hraje první level kapitoly úvod (v jeskyni 18,5 s); `fire=` a `shot=` naplánované dřív nic neudělají.
- Otevřené: oba čekají na verdikt (`verdict-eye`), zvuky nikdo neslyšel; cenu na Ultra změří majitel doma; paprsky slunce #1340 rozpracované. Stránka verdiktů má 18 položek.

## 2026-12-24 — #1397 #1399 #1400 #1403 #1401 #1404 #1356 #1340 verdikty prvního kola a opravy podle nich — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- majitel (23. 12., na issues): menu průhlednější a užší (40 % krytí, šířka podle nejdelšího textu); BepuPhysics vede na bepuentertainment.com a adresa stojí dál od loga; o odpovědi na vzkaz ani e-mail nemluví žádný text; vzkaz neposílá hudbu; konfety jsou menší proužky, v Big Topu i méně. #1398 a #1392 zavřené.
- Na mainu (172ca7d7 až 32f7f1a0): to vše, oslava v Big Topu, „the net“ se slovníčkem `docs/glossary.md` a slunce Louky na 32°.
- ⚠ Nižší slunce uřezávalo stíny stromů směrem ke slunci podél rovné čáry (`SunShadowMap.FitWindow`). Louka je opravená (`Backdrop.WholeThrow`), ostatní scény nikdo nefotil: #1408.
- ⚠ Main Menu a Continue pustí další nahrávku kapitoly místo té, která k levelu patří: #1407.
- Otevřené: druhé kolo verdiktů na https://claude.ai/artifact/WagjewnWdJGm8JqDz57jhd (16 položek, db `odpovedi`); #1402, #1361 a paprsky #1340 rozpracované.

## 2026-12-24 — #1390 Nápověda ukazuje jen koule z kampaně — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- Karta Odd balls má sklo a buckshot, k nim duhovou kouli a Cutter (rozhodnutí majitele z 23. 12.). Osm ostatních druhů čeká v `OddBallCopy.Waiting` mimo stránku. `HelpFiguresTests` čte levely kampaně a spadne, dokud se záznam nepřesune: druh se tak vrátí sám se změnou, která ho do kampaně dá. Test viděn padat.
- Pozor při překreslení Juggleru a Sandbags (#1389): zmizí-li buckshot z kampaně, test si řekne o jeho přesun ze stránky.
- Otevřené: levely louky 6 až 10 (podmínka 0.8.0), nikdo je nemá.

## 2026-12-23 — #1389 #1263 `LevelGen --person`: hráč, který míří od oka — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- Nový režim sondy: dva hráči vidí level ze šestnácti míst, míří do libovolné výšky a chybují o 2°. Zahozený Cymbals: žádné zhoupnutí pod síť, magentová vyjde naprázdno ve 29 kolech ze 100, posledních 15 % stojí 9 ran. To jsou tři výtky majitele.
- `--pressure=<rány>,<krok>` dá rozpočet a krok skla souboru mimo sadu.
- ⚠ Přes kampaň (70 levelů, 8 rozdání) má 56 levelů málo napětí a 18 barvu, která často vyjde naprázdno, i povýšené. Sloupce proto říkají, jaký level je, ne jestli je dobrý; příznaky jsou jen čtyři (`levelgen-probes.md`).
- K prověření hrou: BigTop (oranžová naprázdno v 65 kolech ze 100), Donut a Ghost (kdo bere největší řez, prohraje 5 z 8), Lean, Pagoda, Helix a Spyglass (hráč od oka je v rozpočtu nedohraje ani jednou z 8, ale sonda vysoký sloupec neposouvá dolů jako hra).
- Otevřené: druhé kolo návrhů na místo 54 běží.

## 2026-12-23 — #1397 #1398 #1392 #1400 #1399 menu, dělo, soukromí, adresa, odkazy — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- Na mainu (47524b78 až e53e978d): položky hlavního menu a Extras na černé se 63 % krytí (`MENU_FRONT_BUTTON`, `MenuFrontSlabTests`); dělo v menu stojí jako na začátku levelu a oblet k němu sklápí pohled; `PRIVACY.md` podle poznámek majitele; adresa `bs3d@winphonew.eu` z `AboutCopy.CONTACT_ADDRESS`; odkazy v menu (`MenuLink`, `PageLinks`, `AddressOpener`).
- Každou změnu psal jeden agent a druhý ji nezávisle zkontroloval a opravil.
- ⚠ Test, který měl hlídat seznam v Settings proti stránce o soukromí, na přidaném údaji nespadl, dokud ho kontrola nezkusila rozbít (`BestPractices.md` §10).
- ⚠ `/privacy/` na webu vrací 404, dokud majitel web nenahraje; odkaz v Settings tam vede. Zapsáno na #1388 jako podmínka tagu.
- Otevřené: verdikty na https://claude.ai/artifact/WagjewnWdJGm8JqDz57jhd (db `odpovedi`: `menu-citelnost`, `menu-delo`, `odkazy`, `kontakt`, `menu-kurzor`, `delo-hluboke`, `soukromi-text`); schránku zakládá majitel; #1401 a #1402 rozpracované; #1340 další.

## 2026-12-23 — #1394 #230 nahrávky bez LFS; easter eggy uzavřené; odpovědi majitele — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- majitel: **Git LFS ne**, nahrávky zůstávají v repozitáři jako obyčejné soubory. CI by s LFS vyčerpalo bezplatných 10 GiB stahování asi po jedenácti pushích (`docs/repo-conventions.md`). #1394 zavřené.
- majitel: **další easter eggy se nepřidávají**. #230 zavřené se soupisem; „tvar v troskách“ se nestaví (`easter-eggs.md`).
- majitel téhož dne, zapsáno na issue: červená linie se jmenuje **Síť** (#1356); kulička ve vodě zmizí pod hladinou a šplouchne, i v jezeře jeskyně (#1361); slunce nad loukou níž (#1340); #1397 a #1398 už pro 0.8.0; kontaktní adresa je `bs3d@winphonew.eu` (#1400); cenu oslav na Ultra změří doma (#1401, #1402).
- Levely (#1389, #1390) dělá vedlejší sezení na tomto PC. Tohle sezení pracuje ve worktree pod `C:\BS3D-wt`, ne v `C:\Projects`.
- Otevřené: #1392, #1397 až #1402 rozpracované; #1340 a #1361 čekají.

## 2026-12-23 — #1389 #257 Cymbals zahozen; bedny až po 1.0 — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- majitel (čtyři hry, vždy dohráno: 26, 30, 26 a 31 ran z 36): „necítil jsem v něm žádné napětí“, magentový střed se špatně trefuje a stojí strike, konec je jen odstřelování zbylých bílých nití. Prototyp smazán (commit f3d82ef6 ho drží), poučení v `levelgen-design-lessons.md`.
- majitel: **bedny z kampaně zmizí s Trapeze a vrátí se až po 1.0 společně s dalšími speciálními kuličkami.**
- ⚠ Napětí šlo poznat předem: `line` 2,2 nad čárou a `calls` 0,0, přijaté levely jdou 2,6 až 3,7 pod ni. Za `calls` jsem vydával sloupec `x`.
- Nový sloupec `tail` v `LevelGen --play`: kolik ran padne na posledních 15 % levelu.
- Otevřené: zůstanou v 1.0 broky (Juggler, Sandbags)? Místo 54 se kreslí znovu.

## 2026-12-23 — #1389 #257 prototyp Cymbals; bedny v Trapeze nic nedělají — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- Cymbals (v žádné sadě, pro místo Trapeze, 54): koule rozkrájená na pět svislých kotoučů na vlastních nitích, 384 kuliček, 34 skupin, 24 Hz, 36 ran a sklo po 7. Zahozen, viz výše.
- ⚠ **Od beden v Trapeze se do konstrukce skoro nedá trefit:** z 1683 směrů nejvýš 3 a z většiny stanovišť žádný (přímý let, jeden odraz, stanoviště 15,5, 17,5 a 21,5). Bedna, od které by to šlo, by stála v cestě pohledu z několika stran.
- ⚠ Dvě nitě kotouče na jedné výseči znamenají, že jedna rána shodí celý kotouč (`levelgen-design-lessons.md`, „A ball cut into hung plates“).
- Otevřené: nic, viz výše.

## 2026-12-23 — #1366 ACE Music odpověděl: odkaz ve hře být nemusí — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- Podpora ACE Music majiteli odpověděla: hra obsahuje jen hotové nahrávky a model nenese ani nespouští, takže oddíl 3 licence Flash ve hře odkaz nežádá, ani na Jukeboxu. Stávající uvedení může zůstat.
- majitel: **do Jukeboxu ho dávat nebudeme, stačí About.** Řádek na Jukeboxu tedy už není podmínkou 0.8.0; README, web a soupis licencí zůstávají, jak jsou.
- Issue zavřené. Věta na itch.io při nahrání 0.8.0 je na #1388.

## 2026-12-23 — #1389 Maypole v sadě — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- Maypole je level 55 místo Buntingu (36 ran, sklo po 7): koule na osmi provazech a pod každým malá koule na niti. Juggler a Trapeze se posunuly na 53 a 54.
- majitel (čtyři hry: dvě prohry na čáře, pak 26 a 29 ran): „velmi dobrý - prostorově zajímavý, není zdlouhavý, hráč musí občas přemýšlet, kam vystřelí“; zhoupnutí pod síť se dá zachránit; rozevření spojů nepostřehl; okolo poloviny kapitoly.
- ⚠ Osm provazů tlustých jako celá kulička drží kouli jako rám a nic se nehoupe; girlandy mezi provazy je zakryjí (`levelgen-design-lessons.md`, „A weight on many cords“).
- Otevřené: sedm míst kapitoly: Tightrope 51, Juggler 53 (broky), Trapeze 54 (bedny), Sandbags 56 (broky), Footbridge 57, SafetyNet 59, BigTop 60.

## 2026-12-23 — #1389 Bellows v sadě; na co čeká 0.8.0 — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- Bellows je level 58 místo Chandelieru (37 ran, sklo po 7).
- majitel (pět her: 23, 24, 21 a 25 ran, jednou prohra na čáře): rychle shodit už nejde, houpe se, není moc dlouhý, „spíše delší“, takže druhá polovina kapitoly.
- ⚠ Navržené místo Trapeze jsem nepoužil: je to jediný level s bednami (#257). Kdo ho překreslí, ať je vezme s sebou.
- majitel: **0.8.0 počká na celý Big Top a přeladěnou první kapitolu**; je to první test na dalších hráčích, z nichž některé bude pozorovat; 0.9 vyjde před 1.0, jen když z testu něco vzejde (#1388, `CLAUDE.md`).
- Dotaz autorům ACE odeslal (#1366), řádek na Jukeboxu musí být v 0.8.0. Kontaktní adresa později (#1400).
- Otevřené: viz zápis o Maypole výše.

## 2026-12-23 — #1389 Drape v sadě, Bellows překreslené; odpovědi ze stránky 20. 12. — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- Big Top převzat z RDT-PC. Všech dvanáct odpovědí je na issue; nové #1399 (klikací odkazy) a #1400 (kontaktní e-mail).
- Hotovo: Drape je level 52 místo Hammocku (29 ran, sklo po 6).
- majitel k Bellows: vypadá dobře, ale „na pár výstřelů“ vysoko šla dolů většina mapy. `bigtop-mekky`: zachovat měkké.
- Bellows má sklo ve čtyřech tabulích na mezeru, sousední pláty bez společné barvy a provázky v rozích: nejlepší 1 až 4 rány vezmou 9, 21, 29 a 38 % (dřív 32, 76, 86, 93). 18 Hz, 37 ran, sklo po 7.
- ⚠ Medián sondy levnou cestu nevidí: visící level změř přes `Research/Level-Length/cheapest-shots.py`, než ho dostane majitel.
- Otevřené: majitel nehrál nové Bellows (položka `Spiral` má stejný rozpočet); zbývá osm míst kapitoly; má 0.8.0 čekat na Big Top?

## 2026-12-23 — #none bezpečnostní upozornění webu (domutils) — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- Dependabot 8 a 11 (`domutils`, jen nástroj na sestavení webu): Eleventy 3.1.6 -> 3.2.0, `semver` 7.8.6 a `ws` 8.23.4, výjimka pro `argparse` pryč. `npm audit` čistý, `_site` až na čas v patičce bajt po bajtu stejný.
- ⚠ **Kdo web publikuje, pustí nejdřív `npm ci`:** `publish.ps1` instaluje, jen když `node_modules` chybí (`docs/website.md`).
- Náhled `npx eleventy --serve` po uložení stavěl stránky ze starého obsahu (chyba Eleventy, 3.1.6 i 3.2.0): opraveno, zvuky hry kopíruje obsluha `eleventy.before`. ⚠ Nic nad `Web/` nesmí být passthrough ani sledované (`docs/website.md`).
- Otevřené: nic.

## 2026-12-23 — #1388 #1252 kontrola na NVIDIA před 0.8.0 — GTX 1650 SUPER (MININT-T7HRUO8), Claude Code

- Druhý počítač majitele, `main` 996e88bb: 21 scén na Low a Ultra a Potato (město, polární záře) bez pádu, `nancheck` bez vadného texelu, ladicí vrstva D3D11 bez chyby v 55 bězích (`docs/rendering/strict-drivers.md`).
- Tabulka tierů a benchmark (roj metodou 2) v `quality-measurements.md` a `benchmark.md`: Medium drží 60 FPS všude, High ne v polární záři, horách a městě.
- ⚠ `Tools/d3d-debug-capture.ps1` ztrácel až první sekundu hlášení (7 z 55); opraveno. Hlášení bez varování o swap chainu nemá začátek.
- ⚠ Checkout z doby před #618: staré shadery v `Content/bin` tří spustitelných projektů přepíšou nové, build i testy projdou a hra spadne při startu (`docs/formats-and-tools/build-lines.md`).
- Otevřené: roj metodou 2 na GTX 1060, notebooku s Vega 10 a Pi 5.

## 2026-12-21 — #1387 #1388 BS3D-API#20: nejnovější tabulka stropů říká, co je ve hře — desktop RDT-PC, Claude Code

- BS3D-API#20 je na mainu služby (b52b319, 3310d5c), CI zelené, issue zavřené s důkazy. Tabulky se čtou v pořadí vydání (verze jako čísla, dvě až čtyři čísla jako tag hry, `-rc1` před finálním vydáním, `-rc2` před `-rc10`, vývojová tabulka před každým vydáním) a poslední, která jmenuje aspoň jeden level, je „hra“. Top Players i panel sčítají jen její desky na dané verzi pravidel; přijímání skóre bere dál desky všech tabulek.
- Admin stránka: trychtýř jen levely hry (nad skutečnými tabulkami 70 v sedmi kapitolách), 87 vyřazených až za nimi.
- **Nenasazeno:** tag služby a `update.sh` na Pi jsou majitelovy. Pro tag 0.8.0 to není podmínka; hodí se, než bude číst trychtýř playtestu.
- ⚠ Revize po sloučení našla, že tag `v1.0` by služba nebrala jako vydání: žebříček by dál počítal předchozí. Služba teď při startu loguje, kterou tabulku vzala.
- BS3D-API#21 (týž den, 408159d): poškozený řádek nebo nečitelný soubor tabulky shodil start služby, a tím desky všech vydání; teď se vynechá a zaloguje.
- #1388: Windows balíček ze zkoušky vydání (`dev-18a1901`) jde na čistých datech spustit: menu, oba výběry levelů, level kampaně i nedokončený; součty sedí se `SHA256SUMS`. Balíčky pro Pi a Android nespuštěny.
- Otevřené: nic; tag služby i hry jsou majitelovy.

## 2026-12-21 — #1391 #1390 název a rejstříky známek; úvod Odd balls po nezávislé kontrole — desktop RDT-PC, Claude Code

- #1391: tři kontroly zapsané na issue. USPTO: žádná živá registrace samotných slov BUBBLE SHOOTER (přihláška Ilyon zamítnuta a opuštěna 2018; živá známka je kresba se slovy vyňatými); BUBBLE SHOOTER CLASSIC má nárok na získanou rozlišovací způsobilost. **EUIPO a WIPO nepřečteny** (chtějí prohlížeč). Rozhodnutí je vlastníkovo, položka `nazev-hry` na stránce verdiktů 20. 12.
- ⚠ Stavové stránky USPTO jdou číst přímo (`tsdr.uspto.gov/statusview/sn<číslo>`), občas vrátí 474 bajtů: zkusit znovu. Pomocný agent přehlédl pole „Acquired Distinctiveness Claim“: fakta z rejstříku číst vlastním skriptem po polích, ne jen převzít shrnutí.
- #1390 (dbfe0d51): kontrola dvou sloučení našla jednu větu: úvod Odd balls řadil duhovou kouli a Cutter mezi „the rest“; teď mluví o koulích v clusteru a test drží, že Prism i Cut začínají v kampani.
- ⚠ Delší úvod je v rozložení pro telefon o řádek vyšší (pět místo čtyř): text Nápovědy fotit i tam.

---

## 2026-12-21 — #1390 #1388 Nápověda a karty podle dnešních pravidel; karta modrého kroku; texty k 0.8.0 — desktop RDT-PC, Claude Code

- #1390 na mainu (18a1901b, 0ecd8768): čtyři nepravdivé řádky Nápovědy a karta kamene opraveny, úvod a duhová koule v Odd balls podle #1387; nová karta `feed` při prvním modrém kroku skla („The glass follows what you clear“). `HelpFiguresTests` drží slova u konstant a u souborů levelů.
- ⚠ Záložka The glass stojí při 1600×900 i 1280×720 přesně na výšku stránky: pátý nadpis poslal poslední blok pod posuvník. Nový fakt patří do bloku, který má řádek navíc (`docs/game-shell/help-about-splash.md`).
- ⚠ Modrý krok ve skriptu: `level=Column logshots prism=17,20 fire=18,21`; střelba naslepo dá jen červené.
- #1388: texty pro 0.8.0 (web, README, Pi-Apps) čekají na větvi `1388-public-copy-080`, **neslučovat před tagem**. Galerie webu se přefotí při vydání.
- Otevřené: stránka verdiktů 20. 12. (`louka-delka`, `divne-koule`); karta `feed` je `verdict-newcomer` (#768).

## 2026-12-21 — #1392 stránka o soukromí — desktop RDT-PC, Claude Code

- Na mainu (36762679, ae2d33dc): `PRIVACY.md` v kořeni, web ho vykreslí na `/privacy/` (patička), README odkazuje, v Settings > Online přibyl řádek „In full“ s adresou. Fakta o službě jsou přečtená z BS3D-API (b27ee92), ne z dokumentů hry; soupis je na issue.
- `PrivacyPageTests` drží šest řádků `PrivacyList` a stránku slovo od slova. Zabral do hodiny: #1387 změnil dvě věty a musel stránku opravit.
- ⚠ ONLINE je nejvyšší stránka nastavení a řádkem je její výška vyčerpaná (panel ~10 px od okraje při 1600×900 i 1280×720). Další řádek nebo o řádek delší zalomení sebere Back: `docs/game-shell/settings.md`.
- ⚠ HTML komentář na začátku položky seznamu v Markdownu udělá z položky HTML blok (tučné se nevykreslí); patří na konec řádku.
- ⚠ Místní build nezná výchozí server: `PrivacyList` v testu potřebuje `Server = OnlineScores.DefaultServer`.
- Otevřené: majitel na stránce verdiktů 20. 12. (`soukromi-stranka`: kontakt, lhůty, mazání na požádání; `soukromi-settings`: oko); odkaz na itch.io ručně; web až po `publish-web.cmd`.

## 2026-12-21 — #1387 kampaň sedmi kapitol, ostatních sedm v Extras — desktop RDT-PC, Claude Code

- #1387 na mainu (85c9a2c7): jedna sada, kampaň 1–70 (Meadow, Coil, Tower, Silhouettes, Reveal, Big Top, Arcade), za ní Extras 71–140 jako „Unfinished Chapters“; hranici nese `Levels.json` (`extras`, `prismFrom`). Extras: otevřené, hvězdy se nikam nepočítají, nic se neposílá, tabulka stropů má 70 řádků.
- ⚠ Číslo levelu má dvě čtení: `level=<n>`, logy a dokumenty berou místo v celé sadě, hráč vidí místo ve své části. `BS3DGame.LevelCount` není záměrně: `CampaignLevelCount`, nebo `SetLevelCount`.
- ⚠ Věta nad dlaždicemi se na 3840×1600 lámala do čtyř řádků; snímek v 16:9 to neukázal, našla to revize. Text v mřížce výběru foť i ve 2,4:1.
- Rozhodnuto bez majitele (je na issue): úvodní scéna nikdy z Extras; Prism a Cut v Extras až po dosažení v kampani; v Extras žádný milník kapitoly.
- ⚠ Oprava (týž den): Top Players staré kapitoly NESČÍTÁ. v0.7.0 boduje pravidly v2, main v3, a žebříček se ptá po verzi pravidel; BS3D-API#20 tedy není podmínka tagu 0.8.0 (zbývá z něj pořadí levelů na admin stránce a pravidlo pro v1.0). Lekce: tvrzení o serveru ověř na vydané tabulce stropů, ne jen čtením zdrojů.
- Otevřené: veřejné texty o 140 levelech jsou vypsané na #1388.

## 2026-12-21 — #1366 licence generátorů: oddíl v souboru licencí, otázka na autory ACE Music — desktop RDT-PC, Claude Code

- Na mainu (2bac88fa): `THIRD-PARTY-NOTICES.txt` má oddíl Generated content. Pět modelů má výstup v balíčcích: ACE Music V1 Flash (72 nahrávek), ACE-Step 1.5 (60), Stable Audio 3 (devět efektů), Z-Image-Turbo a Real-ESRGAN (logo). U každého licence a co říká o výstupu. Testy oddíl drží podle `AboutCopy.GENERATED` a hlídají odkaz „ACE Music“ na čtyřech místech.
- Rodin z ACE-Step je šest, ne sedm: Tower i Nebula hrají `nebula`, a ta je z Flash.
- ⚠ Stránka na itch.io odkaz nemá. S 0.8.0 ho majitel doplní ručně; věta je na issue.
- Otevřené (`owner-decision`, stránka 20. 12.): `ace-dotaz`, zda pošle dotaz autorům (kdyby chtěli odkaz na herní obrazovce, model se nepoužije), a `ace-jukebox`, řádek na Jukeboxu.

## 2026-12-21 — #1386 #1388 #1393 záběr na krystaly v jeskyni; podklady k 0.8.0; soupis zdrojů hry — desktop RDT-PC, Claude Code

- #1386 na mainu (e68b6eda, 9d6670de): kamera 2,2 nad jezerem, pohled vzhůru, vzdálenost podle krystalů trsu (`CrystalGlide`), celý trs v obraze i se špičkou. Verdikt oka na stránce 20. 12. (`krystaly-pohled`, mlčení 28. 12.). Test už nedrží krystaly vodorovně (#1160); pořadí záběrů zůstává.
- ⚠ Test, který opakoval vzorec stavitele, jen potvrdil jeho vlastní číslo; našla to kontrola po sloučení. Rámec hlídá promítnutí skutečné sítě přes matice hry (`docs/scenes/cavern.md`).
- #1388: na issue návrh sady pro hráče a poznámek k vydání. Nic se netaguje; čeká na #1387 a na řez majitele.
- #1393 krok 1 hotový (na issue, v repu nic): 173 z 289 zdrojů hry závisí jen na knihovnách; pravidla ne, `GameplayScreen.Rules` volá 13 typů vázaných na zařízení. Kroky 2 až 4 jsou volné, až po uzamčení sedmdesátky.
- Otevřené: #1366 (licence ACE Music) je splatná s 0.8.0.

## 2026-12-21 — #1390 #1340 #1348 #1396 první kapitola změřená a zkontrolovaná; nalezené odpovědi k louce — desktop RDT-PC, Claude Code

- #1390 převzato: louka a poušť změřené sondou, Nápověda (50 tvrzení) a karty tutoriálu (28) proti kódu, vše na issue. Nepravdivé: cíl levelu, tip na čtyři hvězdy, „bottom buys height“ na vysokých levelech, karta kamene. Mezera: modré kroky skla nikdo nevysvětluje.
- Otevřené: opravy v `HelpPage.cs` a `Tutorial.cs` čekají na sloučení #1387 (dohodnuto s jeho relací); otázka `louka-delka` na stránce 20. 12.
- ⚠ Pět odpovědí majitele z 10. 12. k #1340 leželo jedenáct dní v databázi stránky: přišly, když se psal souhrn. Po zkopírování odpovědí přečti databázi ještě jednou.
- majitel (10. 12.): „o trošku bych květiny zmenšil“ → #1396, `FlowersConfig.Size` 0,22 → 0,185 (209abda7), verdikt oka na stránce 20. 12.
- #1348 a čmeláci #1340 přijaty mlčením; #1340 čeká už jen na rozhodnutí o výšce slunce.

## 2026-12-21 — #1389 Bellows, druhý prototyp Big Topu — desktop RDT-PC, Claude Code

- Hotovo: prototyp Bellows v žádné sadě (f172ef8d, c8b9dde9): Concertina (#1290) se čtvrtým plátem přes stejný `DrawStack`, 24 Hz, 572 kuliček, 44 skupin, 26 ran a sklo po 5. Spouštěč `bellows.cmd` (položka Plumb), na stránce verdiktů 20. 12. položka `bellows-1`.
- ⚠ Další plát je další váha na řetízcích horní mezery: na 15 Hz 31 spojů nad dvacetinu koule (0,088), na 24 Hz nejvýš 0,045. `Research/Level-Length/glass-core/ringshot.py` píše stavy po ranách do pásů skla.
- ⚠ Sonda hlásí LOTTERY (11 až 32 ran): rána barvou okvětí do skla shodí až 184 kuliček.
- Kontrolní čtení sloučení 54964466 a 060a8b17: bez vady.
- Otevřené: majitel nehrál Drape ani Bellows a neodpověděl na `bigtop-mekky`; zbývá osm míst kapitoly.

## 2026-12-20 — #1389 Drape, první prototyp Big Topu; zkouška prověšení na vlastní pružině — desktop RDT-PC, Claude Code

- Hotovo: zkouška prověšení spojů (`BS3D_REST_STRETCH`) věší level na jeho vlastní pružině (54964466); prototyp Drape v žádné sadě (060a8b17): dutý buben, pod ním látka z jedné vrstvy, uvnitř tyč, 30 Hz.
- ⚠ `HungLevel` staví každý level na 15 Hz. Big Top (7 až 13 Hz) proto vycházel těsnější, než visí: sedm z deseti drží spoj otevřený víc než dvacetinu koule (Trapeze 0,118). Moje první tabulka na #1389 byla špatně, na issue je opravená.
- ⚠ Prověsit se umí jen plocha v jedné vrstvě, a to složením sítě, ne natažením spojů: lekce v `docs/formats-and-tools/levelgen-design-lessons.md` („A cloth that folds down“).
- Otevřené: stránka verdiktů 20. 12. (`drape-1` k zahrání; `bigtop-mekky`: mají překreslené levely zůstat měkké, nebo stát na tuhých spojích). Majitel zatím nehrál 91, 95 a 100.

## 2026-12-20 — #1388 #1395 porty na Pi a Android žijí dál jako ukázková sestavení — desktop RDT-PC, Claude Code

- majitel: „Všechny tři balíčky, porty označ jako ukázkové. Pořád chceme, aby hra šla spustit na Pi i Androidu [...] Nemám problém připojit telefon a otestovat, že hra běží, stejně tak nemám problém sednout si k Pi a zkusit tam hru.“ Ladění později: na Pi hlavně grafika, na Androidu víc telefonů, ovládání a UI na malém displeji. „To ale necháme až po 1.0 pro Windows.“
- Hotovo (0fd9759a): README, web, poznámky k vydání a popis pro Pi-Apps říkají „preview“. Pravidlo v `CLAUDE.md` a `docs/repo-conventions.md` je opravené: port, který se nespustí, je oprava jako každá jiná; ladění zůstává `parked`.
- Před tagem požádat majitele, ať oba balíčky jednou spustí (CI je nespouští, #1335).
- ⚠ „Není priorita“ jsem napoprvé vyložil jako „majitel se nežádá o běh“. Opravil to do dvou hodin: z „není priorita“ nedělat zákaz bez zeptání.
- Otevřené: web jde ven až po `publish-web.cmd`; text na itch.io a popis v PR pro Pi-Apps (#858) upravuje majitel.

## 2026-12-20 — #1278 Frond povýšen, jeskyně v novém pořadí, issue zavřená — desktop RDT-PC, Claude Code

- majitel (stránka 18. 12., odpovědi v #1278): Frond se sklem **Povýšit**, pořadí jeskyně **OK**.
- Frond je v sadě místo Fossilu (39 ran, sklo po 8: majitelova dohra 33 a šest). Jeskyně: 51 Lamp, 52 Brig, 53 Casket, 54 Druse, 55 Brilliant, 56 Plumb, 57 Kernel, 58 Cask, 59 Frond, 60 Bulb (boss). Merge 09c2625f, dodatek po kontrole c7da9b63.
- Druse má 31 ran a sklo po 6 (pravidlo ze 6. 12.: medián sondy 28 a tři). Povýšená byla na rozpočtu Grotto 41/8 a majitel ji dohrál za 19, 21 a 22.
- ⚠ Prototyp hraje pod rozpočtem cizí položky. Při povýšení přečti majitelovy počty ran (`Logs/last-run.log` a `Stats.json` ve složce z `userdata=`) a rozpočet spočítej podle pravidla; Druse tak zůstala den o deset ran dražší.
- ⚠ Frond věší černou vedle hnědé (drahokamy 7,0, mezi hranicemi); majitel je ve hře rozeznal (`ball-palette.md`).
- Otevřené: Big Top v #1389, čeká na majitelovo zahrání levelů 91, 95 a 100.

## 2026-12-20 — #1395 v1.0 míří na Windows, porty na Pi a Android čekají — desktop RDT-PC, Claude Code

- majitel: „Verze 1.0 bude cílena primárně na Windows. Android a Pi verze nyní nejsou priorita - ty se budou ladit separátně v budoucnu.“ Důvod: obě platformy potřebují vlastní hráče (telefon se ovládá dotykem, Pi kreslí jinou grafiku); před zveřejněním pro ně bude potřeba hodně playtestů.
- Hotovo: pravidlo v `CLAUDE.md` nahrazuje výjimky pro Pi (10-13) a Android (11-04), důvody jsou v `docs/repo-conventions.md` (c3aa656c, 4da4046d). Štítek `parked` je můj výklad, majitel žádný nejmenoval: #785, #1047, #988. #858 a tři `verdict-newcomer` issues Androidu jsou beze změny. #1395 zavřeno.
- Porty se dál sestavují v CI a vydání dál nese všechny tři balíčky, nebo nic. Před 1.0 se na nich neladí. (Věta, že se majitel nežádá o běh na telefonu ani na Pi, neplatí: opravil ji týž večer, viz zápis #1388 výše.)
- ⚠ Skórovací služba běží na Pi 5 jako server: portu se netýká a práce na ní pokračuje.
- ⚠ První návrh pravidla vkládal můj výklad do úst majiteli; našla to kontrola diffu. Výrok a pracovní pravidlo se píšou odděleně.
- Otevřené (#1388): zodpovězeno týž večer, všechny tři balíčky, porty jako ukázkové (zápis výše).

## 2026-12-19 — #1387 #1388 #1389 #1390 #1391 #1392 #1393 #1394 #1395 revize projektu: nová issues a úklid — desktop RDT-PC, Claude Code

- Hotovo: revize repozitáře a issues na žádost majitele (jen čtení). Založeno:
  - #1387 kampaň je sedm kapitol, zbylých sedm jde do Extras;
  - #1388 v0.8.0 jako playtest;
  - #1389 Big Top (odděleno z #1278, které se zavře s jeskyní);
  - #1390 první kapitola proti dnešním pravidlům;
  - #1391 název a ochranné známky; #1392 stránka o soukromí;
  - #1393 pravidla hry do knihovny (až po uzamčení sedmdesátky); #1394 váha repozitáře;
  - #1395 definice hotového v1.0 a milník.
- Úklid: zavřena #400, #838, #851; #1366 už není `priority-low`; z #988 sundán `in-progress`.
- majitel: před 1.0 vyjde aspoň 0.8 jako playtest. Hra je zdarma, 1.0 nebude na Steamu ani Google Play. Kapitoly nepoužitých scén jdou do Extras jako rozpracované: nikdy do žebříčků a nic se z nich neposílá.
- Odstraněno 22 starých worktrees; jejich `Screenshots` jsou v `..\BS3D-worktree-screenshots`.
- ⚠ Průchody #400 se dál zapisují k issues, která čtou, a sem.
- Milník `v1.0` založen se čtrnácti issues; `CLAUDE.md` říká, že jeho issues jdou před neoznačenými mimo něj a před `priority-low` (660567ae).
- Otevřené: na #1395 dvě otázky pro majitele (co v1.0 slibuje na Pi a Androidu; potvrzení seznamu).

## 2026-12-19 — #1278 #1384 #1383 Bulb a Druse povýšeny, Frond se sklem, návrh pořadí jeskyně — desktop RDT-PC, Claude Code

- Odpovědi ze stránky 18. 12. jsou v issues:
  - #1384 a #1383: OK, obě issue zavřené;
  - Bulb a Druse: Povýšit;
  - Frond: Upravit („pár průhledných kuliček“, černá z prvního kola se musela zahodit a s ní streak).
- Bulb je level 51 místo Onion, Druse level 56 místo Grotto (f9418579, dodatky po kontrole 0ca7b3be).
- ⚠ Víčko Druse je hnědé a stříbrné: `ChapterPaletteTests` odmítl černou a stříbrnou, které jeskyně slévá. Prototypy ten test neprocházejí.
- ⚠ `PrimeContactsTests` visí Tesseract. Shluk, který se v první sekundě hýbe (Bulb, 0,007), rozdíl zesílí.
- Frond má čtyři dvojice skla (095e00cd); osm dvojic zlevnilo level.
- Otevřené: Frond a pořadí jeskyně na stránce; Big Top až po jeskyni (změřený, prosba o zahrání v #1278).

## 2026-12-18 — #1278 #1384 Bulb, Frond, Druse ve třetím kole; jiskry opravené — desktop RDT-PC, Claude Code

- #1384 opraveno po kontrole (98e2ef2a): buňka jiskry se bere z pohledu koule, ne ze zrcadla. Na stránce 18. 12. je v2.
- Jeskyně, třetí kola na stránce 18. 12. ke zahrání (spouštěče `bulb.cmd`, `frond.cmd`, `druse.cmd`):
  - Bulb (929a7aad): cibule na krčku a osm cibulek na řetízcích, které se houpou;
  - Frond (8e528e76): stočené kapradiny v kameni ze skvrn, uvolněné se rozvinou k síti;
  - Druse (5bc25aa3): geoda, jejíž plátky se po sestřelení zámku rozevřou.
- ⚠ Sonda nerozliší houpání od skla, které spouští tuhé těleso. Hustá mřížka je jedno tuhé těleso a hýbe se jen to, co visí na tenkém (`levelgen-design-lessons.md`).
- ⚠ `--playfile=` bere rozpočet a sklo záznamu podle jména souboru; prototyp se měří jako `Eleven.json`, `Fossil.json` nebo `Grotto.json` (`levelgen-probes.md`).
- Otevřené: odpovědi na stránce 18. 12.; pak pořadí kapitoly (Casket a Lamp blízko začátku, Brig v první třetině, boss na konec).

## 2026-12-18 — #1385 klávesnice a pruh ukazují čtyři kuličky — desktop RDT-PC, Claude Code

- Hotovo: F1 je kulička k vystřelení, F2 až F4 tři další. Zbytek klávesnice a mezerník zůstávají v barvě nabité. Pruh vpravo dole má čtyři kuličky místo pěti.
- majitel: pět je zbytečně moc, jako hráč přemýšlí dvě až tři kuličky dopředu.
- Počet drží `Magazine.READOUT_SIZE` pro klávesnici i pruh. Hlaveň má dál pět (`Magazine.SIZE`): je podle nich dlouhá.
- ⚠ `dotnet build --no-dependencies` na Game vyhodí z výstupu shadery a hra hned skončí; oprava je obyčejný build.
- Otevřené: nic. Na skutečné klávesnici to agent neviděl.

## 2026-12-18 — #1278 #1384 #1383 #1363 Casket, Brig, Lamp povýšeny; jiskry v drahokamech; lem mince — desktop RDT-PC, Claude Code

- majitel (stránka 17. 12., uzavřená; další verdikty jdou na novou stránku „BS3D: verdikty 18. 12.“):
  - Casket, Brig a Lamp: povýšit (59b20a2f, opravy po kontrole 2820ff42);
  - Bulb, Frond, Druse: upravit, nuda, svislé pruhy ke sklu a žádná fyzika;
  - #1363 OK (datum 18. 12., 3767597d; vydá sám přes `Web\publish.ps1`);
  - #1383: lem i kolem mince (dda23d75).
- #1384 (b692fe98): světlušky v plošce drahokamu jsou bod, ne celá ploška. Celá svítící ploška četl jako bílý hranatý reflektor.
- ⚠ Rig kapitoly: jiskry posunuly černou/hnědou na 7,0, mezi čáry. Žádný jeskynní level ji nevěší.
- Otevřené: #1384 a #1383 na nové stránce; přepracovat Bulb, Frond, Druse; pořadí kapitoly.

## 2026-12-18 — #1278 jeskyně celá překreslená: Plumb povýšen, Druse, Casket, Brig, Lamp na stránce; #1382 OK — desktop RDT-PC, Claude Code

- majitel: Plumb povýšit (úroveň 57 místo Scales, 9e0d0a36), #1382 OK (zavřeno).
- Na stránce „BS3D: verdikty 17. 12.“ přibyly, všechny se skleněnými dveřmi:
  - Druse místo Grotto (3a1981b5), 41/8;
  - Casket místo Chest (7722e7ef), 38/12;
  - Brig místo Ship (77954d68), 46/10;
  - Lamp místo Lantern (90461fbe), 41/8.
  Čísla jsou v tabulce na #1278.
- Spojování osamělých koulí je sdílené, `JoinLoneBalls` v `Shared.cs`.
- ⚠ Těžká bedna a jednobuněčná nádrž prohrávají na čáře, ne na koulích: nechávají vlastní krok skla.
- ⚠ Zátka v barvě stěny svaří tyče.
- ⚠ Okno uprostřed jednobuněčného pruhu ho rozřízne.
- Hratelné záznamy teď běží na rozpočtech prototypů. Při „Vrať“ obnovit: Onion 48/8, Chest 56/12, Fossil 36/9, Grotto 52/10, Ship 54/10, Lantern 58/7.
- Otevřené: odpovědi na šest prototypů; pořadí kapitoly (boss na konec).

## 2026-12-17 — #1278 #1376 Kernel povýšen; Bulb a Frond na stránce; závoj OK — desktop RDT-PC, Claude Code

- majitel (stránka „BS3D: verdikty 17. 12.“): Kernel povýšit, závoj #1376 OK (zavřeno).
- Kernel je úroveň 54 místo Manga (86521b36, opravy po recenzi d949148d). `BeingRedrawn` je prázdný; test `TheCheckFindsTheCavernsPairs` ukazuje, že kontrola dvojic v jeskyni chytá syntetická data.
- Prototypy na stránce:
  - Bulb (5bb73436) místo Onion, 38/8: polovina cibule zavěšená za řez, 10 spirálových dílců; sonda 41 skupin, 15/16.
  - Frond (4de76f5c) místo Fossil, 40/8: kapradina v kameni z 20 dílců se skleněnými okny; 33 skupin, 14/16.
- ⚠ Kámen z malých bloků se trhá na visící končetiny. Opravný průchod emitoru přebarví osamělý kámen vedle zapečetěné kapradiny na zelenou; návrh je musí spojit sám (`docs/formats-and-tools/levelgen-design-lessons.md`).
- Otevřené: odpovědi na Plumb, Bulb, Frond a #1382; Chest, Grotto a Ship jsou pod 26 ranami; pořadí kapitoly.

## 2026-12-17 — #1363 článek „Five out of five, blind“ — desktop RDT-PC, Claude Code

- Hotovo (983ab710, po kontrole faktů 4ac77234): článek o volbě hudebního modelu se čtyřmi slepými dvojicemi k vyzkoušení. Odpověď je v `<details>`, takže funguje bez skriptu i ve feedu. Punková dvojice chybí, protože její zadání jmenuje skutečnou kapelu. Vzorky jsou první minuta, srovnaná hlasitost, MP3 128 kb/s, 7,4 MB.
- ⚠ Kontrola faktů nenašla špatné číslo, ale šest zavádějících vět: majitel slyšel písmena, ne jména; přegenerováno je jen sedm kapitol; „každá nahrávka“ by zahrnula i efekty ze Stable Audio.
- ⚠ Headless Edge má minimální šířku okna kolem 500 px. Kontrolu na 400 px dělá až `Emulation.setDeviceMetricsOverride`.
- Otevřené: zveřejní majitel (`Web\publish.ps1`); datum nastavit na den zveřejnění.

## 2026-12-17 — #1383 tlustý okraj kolem BUBBLE SHOOTER v logu menu — desktop RDT-PC, Claude Code

- Hotovo (335f1665, po revizi d3a27355): kolem písmen BUBBLE SHOOTER je tmavý okraj tlustý jako u 3D (`FINE_RIM_WIDTH` = `BADGE_RIM_WIDTH` × `FINE_BADGE_SCALE`, asi 0,081 výšky verzálky). Tenký keyline (0,030) zůstává. Disk ustoupil o 0,05.
- ⚠ Tlustý okraj kreslený po písmenech se u písmene blíž k objektivu dostal před hranu souseda a uřízl z ní korálky. Kreslený celý před písmeny zase spojil písmena, která se na obrazovce překrývají (E a R). Proto pořadí: disk, okraje, písmena, tenké keyliny. Potato kreslí ve stejném pořadí. Průchod jen do hloubky před okraji revize zrušila: ušetří jen tam, kde ovladač přeskočí shader bez barvy, a stojí 15 volání navíc.
- Otevřené: oko majitele (verdict-eye); cena snímku nezměřena.

## 2026-12-17 — #1278 Neon City: Reel a Donut po přebarvení — desktop RDT-PC, Claude Code

- majitel po hraní: „reel i donut jsou ok“. Reel (zelená místo stříbrné) a Donut (čtyři barvy) zůstávají, jak jsou na mainu.
- Rozpočty stojí: Reel 29, sklo po 6; Donut 36, sklo po 7. Počty výstřelů nedal, takže není jeho výhra + 6.
- Neon City je tím celé zahrané a schválené, včetně pořadí.
- Otevřené: Big Top čeká na jeho volbu; na jeho ano ho bere session Cavernu.

## 2026-12-17 — #1278 Plumb se skleněnými okny; #1376 závoj roste jen do šířky širokého displeje — desktop RDT-PC, Claude Code

- Hotovo #1278 (3c9384ab, 9f50b976): do trubky Plumbu je vyříznuto osm skleněných oken o šířce jedné buňky. Žádná bílá, čtyři barvy, rozpočet 26/5. Při 16 rozdáních dohraje 16 z 16, „nemám kam“ 1 % (dřív 8 %, skoro vše žlutá a azurová).
- ⚠ Dveře, které chtějí i vnější barvy, se spotřebují brzy: čtyři široká okna rozbily jako první vnější barvy.
- Hotovo #1376 (67be15fa, 4d7b09cf): logo zabírá 0,35–0,36 šířky na 2,4:1 a 0,54 na 4:3, kde jeho rámeček přechází přes shluk. Nad 0,37 šířky už závoj neroste. Široký displej beze změny.
- Spouštěče v `level-length` teď běží z `..\BS3D-play` (Release, `play-latest -NoRun`). ⚠ Hlavní checkout drží jiné session, ani ff v něm.
- Otevřené: stránka verdiktů 17. 12. (Kernel, Plumb, #1376, #1382).

## 2026-12-17 — #1380 jméno scény těsně pod jménem kapitoly — desktop RDT-PC, Claude Code

- majitel: jméno scény patří ke jménu kapitoly, stálo od něj dál než od šedého řádku pod ním.
- Hotovo: mezi účařím nadpisu a verzálkami scény je 16 jednotek (`SCENE_SUBTITLE_GAP`, záporný horní okraj podle tabulek Antonu). Na 1920x1080 je mezera 8 px proti 18 pod scénou (dřív 26 proti 18), na telefonu 10 px (dřív 42). Hlavička je teď nižší než šipka, takže řádek neroste a `SCENE_LINE_GROWTH` zmizel. Mřížka stojí, kde stála.
- ⚠ Myra 1.6.3 bere záporný `Margin` tak, jak je: label nakreslí výš a ve stacku zabere méně (ověřeno dekompilací a snímky).
- majitel: „Vypadá to dobře“ (17. 12.), #1380 zavřené.

## 2026-12-17 — #1382 bílé plošky drahokamu blikaly při pohybu — desktop RDT-PC, Claude Code

- Hotovo (ab640337, 1a7269b3): světlušky jeskynního drahokamu losovaly plošky podle polohy koule (`round(centre*4)`), takže pohybující se koule (náboje v hlavni, houpající se shluk) přelosovaly každou čtvrtinu jednotky. Los teď bere, která koule to je: `ModelInstance.Seed` (TEXCOORD8), tedy handle tělesa, `Magazine.Serial` náboje a index buňky. Před hashováním se zaokrouhlí (pojistka pro karty, které konstantu neinterpolují přesně).
- Změřeno: ostatních šest kapitol je pixel po pixelu stejných, cena beze změny. Numpy model: 88 % → 7 % svítící plochy přepnuté za snímek.
- ⚠ Sestava, která bere jednu kouli na barvu, teď čte los té koule, ne barvu. Páry drahokamu měř na obou řadách (`docs/scenes/cavern.md`).
- Otevřené: verdikt majitele v pohybu (`verdict-eye`).

## 2026-12-17 — #1278 jeskyně: Brilliant a Cask v kampani, Kernel se skleněným knoflíkem — desktop RDT-PC, Claude Code

- Hotovo: majitel hrál čtyři prototypy. Brilliant (55, místo Sparku, 28/6) a Cask (58, místo Springu, 40/8) povýšeny (74f928ab, f2a200e2). Spring.json je pryč z `BeingRedrawn`.
- majitel: u Kernelu a Plumbu nemá kam dát první kouli barvy uzavřeného jádra; Plumb je nudný a má moc bílé. U Casku chválí „hady“ bílých obručí. Nápad pro Big Top (něco skrytého, co po uvolnění poklesne jako látka) je v #1290.
- Kernel: knoflík je sklo, dveře, které otevře každá barva (ceadc0ec). „Nemám kam“ kleslo z 5 % na 0 %, při 31/6 dohraje 15 z 16.
- ⚠ Uzavřené jádro potřebuje dveře, které otevře každá barva. Skleněné cvočky na kurzu u stropu se nedají dohrát.
- Otevřené: Plumb přepracovat, pak Kernel dát majiteli zahrát, zbylé čtyři levely a pořadí kapitoly.

## 2026-12-17 — #1380 jméno scény pod jménem kapitoly ve výběru levelu — desktop RDT-PC, Claude Code

- Hotovo: pod nadpisem kapitoly stojí scéna („Aurora“ pod THE SILHOUETTES), písmem displeje 80 v `MENU_TEXT_BODY`. Scény se čtou jednou za sadu z `LevelSet.ChapterScenes`. High Scores beze změny.
- ⚠ Řádek pageru je vysoký jako vyšší z hlavičky a šipky s ramenem. Na monitoru tak podnadpis přidal 28 jednotek, na telefonu nic. Rezerva o 28 navíc i na telefonu ořízla mřížku a stránka se zmenšila na 1,31x (cíle pod 9 mm). Rezerva proto roste jen na monitoru. Zjištěno pokusem se skrytým podnadpisem.
- Otevřené: oko majitele (verdict-eye). THE MEADOW / Meadow a THE BIG TOP / Big Top se opakují.

## 2026-12-17 — #1349 hranice kontrastu: Aurora se čte — desktop RDT-PC, Claude Code

- majitel: černou a hnědou (Anchor, Guitar, Teapot) i černou a stříbrnou (Key) na mramoru v Auroře rozliší, stříbrná je „výrazně světlejší“. Obě dvojice 7,4.
- Hranice tedy leží mezi 6,9 (sloučená, Reel) a 7,4 (čte se). Big Top (červená/oranžová 8,2) a Poušť (černá/stříbrná 7,6) jsou nad ní; mezi 6,9 a 7,4 dnes neleží žádná dvojice. Plná váha světlosti tři body neseřadí (Aurora 7,5 pod neonem 11,9).
- ⚠ Hranice je půl jednotky, uvnitř šumu tepu: přebarvení, které dá dvojici kolem 7, změř znovu s víc snímky.
- #1349 zavřeno. Výjimky Mango a Spring zůstávají do náhrady (vedlejší session).

## 2026-12-15 — #1349 kontrola kontrastu v levelu: ChapterPaletteTests — desktop RDT-PC, Claude Code

- Hotovo: třináct barev změřeno na rigu ve scéně, nebi a stylu každé ze sedmi kapitol (CIEDE2000, světlost poloviční váhou jako #395). Tabulka je v `ball-palette.md`, v oddílu „The seven chapters“.
- Kalibrace: černá/stříbrná na kovu v neonu 6,9 (majitel je zaměnil, Reel); bílá/žlutá na plážovém míči v poušti 11,6 (osm levelů bez výhrad). Při plné váze světlosti obě 11,9 a 11,6, nerozliší je.
- Nový test odmítne dvojici ≤ 6,9 (neon černá/stříbrná, jeskyně černá/stříbrná a červená/oranžová). Mango a Spring jsou výjimky, dokud je nenahradí Kernel a Cask. Viděn selhat.
- Otevřené: dvojice mezi 6,9 a 11,6 čekají na oko majitele (Aurora: Anchor, Guitar, Teapot, Key; Big Top červená/oranžová).

## 2026-12-15 — #1374 vzhled koulí v pěti kapitolách; #1376 #1346 — desktop RDT-PC, Claude Code (noční běh)

- **#1376** logo v menu: měkký fialový závoj místo záře a obrysu, 3 a D se neprolínají (722ea2ff).
- **#1346:** Amphora a Saturn utaženy pod dvacetinu koule (0122d017).
- **#1374**, každá scéna jen svým stylem za `[branch]`, ostatní bajtově shodné:
  - polární záře: mramor zrcadlí záclony (2562d18f);
  - jeskyně: třpyt světlušek v drahokamech (7b7e194d, 2cd2a497);
  - šapitó: lem reflektorů po temeni vlny (29531522);
  - poušť: duny v lesku pod koulí (a518826d);
  - hory: třetina ledových plátů blýskne sluncem, ve stínu mraku ne (6e02c894, 6f518b1d).
- ⚠ Lesk jednou barvou přes všechny sbližuje tmavé: škálovat jasem koule.
- ⚠ `floor()` středu koule sedí na remíze mřížky; `round(centre*4)`.
- ⚠ `KeySunlight` mimo `[branch]` stál 0,4 ms, za `flash > 0` 0,1 ms.
- Otevřené: verdikty na https://claude.ai/artifact/RKXeEztamtsDp1WF9Lw9Bh (db `odpovedi`).

## 2026-12-15 — #1278 Jeskyně: prototypy Brilliant, Plumb, Cask, Kernel — desktop RDT-PC, Claude Code (noční běh)

- majitel: další kapitola je Jeskyně; 3–4 prototypy k rannímu hraní, nic se nepovyšuje bez jeho hry.
- Brilliant (Spark, 28/7), Plumb (Scales, 31/7), Cask (Spring, 40/8), Kernel (Mango, 33/7). Spouštěče jsou v `C:\Users\panrd\AI\output\level-length`. Záznamy v sadě jsou nastavené na rozpočty prototypů; při zamítnutí je vrátit na 42/8, 44/8, 48/9 a 36/7.
- ⚠ Uzavřené barvy odhalení se rozdávají, i když nemají kam: dvě z pěti, ne tři.
- ⚠ Dvě spirály, které se kříží, přeseknou jedna druhou; Cask je vine stejným směrem.
- ⚠ Kruh jednu buňku tlustý se na úhlopříčkách rozpadne na oblouky.
- ⚠ Čtvrtotočka mřížky (x,z)→(18−z,x) platí jen na lichých vrstvách.
- ⚠ Skořápka ze skupin, které nesahají ke sklu (cihly), se trhá na cáry, které visí jako lana přes čáru; dužiny od skla drží.
- Otevřené: jeho hra.

## 2026-12-14 — #1278 Neon City: barvy Reel a Donut — desktop RDT-PC, Claude Code

- majitel po hraní: Orb má dobré barvy; v Reelu jsou šedá a černá zaměnitelné; Donut má moc barev, které k sobě nejdou.
- Reel: zelená místo stříbrné, hra beze změny. Donut: čtyři barvy (purpur, azur, žlutá, námořnická) v deseti pruzích přes tři pásy, 40 skupin, rozpočet 36, sklo 7.
- ⚠ Tenký spodní pás je řetěz: u dna jedna vrstva → 10 ze 16 u čáry; dvě vrstvy drží.
- Rozpočty Zigguratu, Trophy a Reelu stojí i po jeho hraní.
- 12-15: majitel pořadí schválil; Cavern převzala jiná session, majitel pokračuje tam. Neon City je hotová.

## 2026-12-14 — #1051 tlačítko přesného míření; #1373 zavřeno; #1374 výchozí měření — desktop RDT-PC, Claude Code

- **#1051:** s *Aim on the right* stálo tlačítko přesného míření přes profil levelu vlevo. Teď stojí hned za jeho pravým okrajem (`PlayHud.ProfileRight`), ve stejné výšce (5f4bdc13). Ověřeno snímky na Cannonball a Belfry.
- **#1373 zavřeno:** obsah, Settings, telefon i Pi jsou ověřené (Pi ověřilo sezení BS3DServer). Zvuk na Pi nikdo neposlouchal.
- **#1374:** změřena paleta zbylých pěti dvojic, jen páry, které kapitola opravdu věší (komentář v issue). Nejtěsnější je black/silver 4,1 dE v Key (mramor pod polární září), pak red/orange: drahokam 6,4, mramor 7,0, vlna 7,7.
- ⚠ Lichá měření palety chytají periodický záblesk (všechno kromě černé zesvětlí); platí jen ustálené sudé snímky.
- Otevřené: #1374 dalších šest scén; claim uvolněn.

## 2026-12-14 — #1379 písmo načítací obrazovky: Modern DOS 8x16 — desktop RDT-PC, Claude Code

- Konzole má teď písmo **Modern DOS 8x16** (CC0 1.0, verze 20190101.02) místo Unscii. B má rovný pas jako na VGA. `console-font.py` čte pixely přímo z TTF.
- Změřeno proti Perfect DOS VGA 437 ve stejné mřížce: Modern DOS se liší ve 2,1 % inkoustu řádků, Unscii v 17,1 %. Záložní Px437 (CC BY-SA) proto není potřeba.
- ⚠ Perfect DOS VGA 437 nemá licenci, slouží jen jako reference (`--reference`).
- Otevřené: verdikt oka na stránce s verdikty.

## 2026-12-14 — #1377 „Fire!“ na telefonu nad palebnou polovinou; #1374 louka — desktop RDT-PC, Claude Code

- **#1377:** na dotyku stojí čip uprostřed poloviny, kde ťuknutí střílí: vpravo, nebo vlevo s *Aim on the right*. Je ve výšce 0,66 obrazovky (`FireHint.TouchCentre`). Klávesnice, myš a pad ho mají dál pod zaměřovačem. `FireHintTests` ho drží v palebné polovině; test byl viděn padat na staré poloze. Ověřeno snímky Windows Game s `touch` při obou nastaveních, na telefon se neinstalovalo (instalace shazuje 120 Hz).
- ⚠ S *Aim on the right* stojí tlačítko přesného míření přes náhled levelu vlevo nahoře; to je starší, mimo tuhle změnu.
- **#1374 louka sloučena (7085b426):** bubliny berou od slunce osvícenou a stinnou stranu (podíl světla oblohy, ne přidaný jas: s jasem žlutá zbělela). Je na stránce s verdikty vedle #1372; mlčení zavírá 21. 12.
- ⚠ U polární záře mramor záři neodráží ani osmkrát zesílený (jen tenká zelená linka na okraji), proto zahozeno.
- Otevřené: #1374 další scény.

## 2026-12-14 — #1278 Neon City: Spiral a Orb povýšeny, pořadí kapitoly — desktop RDT-PC, Claude Code

- majitel o **Spiral** (místo Cube): „Tvarově i barevně vypadá dobře. Obtížnost i délka je vyvážená.“ Jeho výhra 29 střel po jedné prohře u čáry. Rozpočet 37, sklo 7 (sonda 34 + 3).
- majitel o **Orb** (místo Globe): tvar dobrý, delší, ale únosně; chce náhradu za červenou. Poledníky jsou teď purpurové a bílé; sondy beze změny. Jeho výhry 24, 29, 30. Rozpočet 35, sklo 7.
- Všech deset levelů Neon City je překresleno nebo změřeno. Čtyři ponechané (Ziggurat, Reel, Donut, Trophy) mají přísnější rozpočet podle sondy: 32, 29, 34, 28 (bylo 52–60).
- **Pořadí kapitoly**: Ziggurat, Trophy, Reel, Spiral, Tetra, Donut, Twist, Orb, Ghost, **Weave** (boss). Hudba zůstává u míst.
- Otevřené: majitel hraje ty čtyři (jeho výhra + 6) a pořadí; Donut nosí 9 barev.

## 2026-12-14 — #1372 průlet jako jeden pohyb, #1375 zavřeno — desktop RDT-PC, Claude Code

Hotovo:
- **Verdikty:** #1375 OK, zavřené. U #1372 zase „Vrať“: pohled na strop působil jako tři animace a má být jedna plynulá.
- **#1372 (1c48ed95):** části pohybu se teď překrývají (LEAD, SLANT_FROM před DESCENT_SHARE, Pull od PULL_FROM). Odlet drží náklon a nevrací se do kolmého pohledu. Nový test hlídá, že obraz nikde nezpomalí pod čtvrtinu běžného kroužení, nejpomaleji 29 %.
- Ptám se potřetí na stránce s obrázkovými sekvencemi před a po: https://claude.ai/artifact/Y2CkHQUcEaPnErCtHTf4Sm.
- **Telefon:** majitel slyší lepší prostorový stereo zvuk. Zapsáno u #1373, příčina neověřena.

Poučení:
- Režim `capture=` natáčí hru, ne menu. Pohyb v menu ukáže série snímků po půl sekundě (`shot=` se seznamem časů).
- Slabší odsun při odletu (0,35) pod nízkou střechou prořízl desku Helixu.

---

## 2026-12-14 — Odpovědi z verdiktů, #1372, #1375, #1365, #1373 na telefonu — desktop RDT-PC, Claude Code

Hotovo:
- **Verdikty:** OK na #1353, #1367, #1368, #1369 a #1370, všechny zavřené. Z poznámek jsou nové #1374 (ladit styl koulí ve scéně jeho kapitoly) a #1375 (okraj desek na 50 %, `MENU_EDGE_OPACITY`, 8e8d0d46).
- **#1372** dostal „Vrať“ s poznámkou „dál, ať je strop pořád většina záběru“. Šikmý pohled teď stojí 0,38 výšky, ze které je vidět celé sklo (15,1 j.), a nový test hlídá celé sklo v záběru (5a336c04). Znovu se ptám na stránce https://claude.ai/artifact/Uoy16yxWweEGvYD6aBDzGJ.
- **#1365:** menu A (downtempo) a pauza A (bossa nova), mastery jsou v `masters-1365`; issue zavřené.
- **#1373:** telefon na 3.8.6.1 OK (7 scén, snímky obrazovky). Pi neodpovídá na SSH.

Poučení: majitelova poznámka „Vrať“ může znamenat „přepracuj“, a jeho „většina záběru“ se dá ohlídat testem (rohy skla v záběru).

---

## 2026-12-14 — #1365 Hudba menu a pauzy: kandidáti Flash naslepo — desktop RDT-PC, Claude Code

Hotovo: 8 renderů ACE Music V1 Flash (4 klidná zadání × 2 seedy). Stránka naslepo má na sekci 4 smyčky srovnané na −19,5 dBFS RMS, mezi nimi současnou (https://claude.ai/artifact/9tmwTVQB4rso7eCR4A5y5R). Klíč je na issue a v `C:\Users\panrd\AI\acemusic\out\1365`. Issue má `owner-decision`; ve hře se nic nemění, dokud nevybere.

Poučení: u klidných zadání drží šev v rytmu jen asi polovina renderů. Dva neměly čistý šev v žádném okně (45–200 s), dva jiné ho měly jen v kratším okně, takže je potřeba zkoušet okna `loop_crossfade.py`. libsndfile (soundfile) padá s kódem 127 bez výpisu, když zapisuje minuty Vorbisu jedním voláním; zapisuj po blocích.

---

## 2026-12-14 — #400 průchod 27 (úzký) — desktop RDT-PC, Claude Code

Tři čtenáři (Sonnet) přečetli dnešní kódová sloučení #1352, #1367, #1371, #1370, #1369, #1368, #1372, #1373, #1353 a kód #1364. Chybu v běhu nenašli; každý nález jsem ověřil v kódu.

Opraveno: dva testy mohly projít naprázdno (`TopLevelAttachTests` přeskočil případ bez nižší buňky, `DropFunnelTests` neměl pojistku, že lety měří; měří 27 z 36). `GlassPassTests` vynechával Medium pod střechou, který hra létá: nyní létá a projde. Přeměřeno a opraveno v `menu-camera.md`: 3,08 od lana (ne 4,1), 0,38 pod nízkou střechou, 22,7 j/s. Dále zastaralá časová osa `menuglass=pass`, +1,01 dBFS, `release.yml`, `LevelSet`, komentáře v City.fxh a menu, docstring generátoru (neplatné escape). Náhodný výběr náhledové mapy byl zkreslený ve prospěch položky za právě hranou. Kov v Neon City: laloky záře slábnou k pólům (atan2).

Poučení: čísla v dokumentu, která test tiskne jen při selhání, zastarají nepozorovaně.

---

## 2026-12-14 — #1353 Neon City: broušený kov zrcadlí město — desktop RDT-PC, Claude Code

Hotovo: kov v Neon City nezrcadlí venkovní oblohu s ostrým horizontem (jediná hrana na kouli, kde se broušení lámalo do „zoubků“), ale širokou záři obou neonů kolem horizontu nad měkkým horizontem a světlejší zemí (`MetalSkylineGlow`, `NeonConfig.MetalSkyline` 0,3; jinde 0). Hra ji předává v `SetScene`, Testbed a editor před každým kreslením koulí. Výsledky: nejtěsnější pár barev 8,5 → 14,7 dE, kontrola detailu 0,98, cena +0,06 až 0,08 ms, kovový shader o 42 slotů delší, GL překlad prošel.

Poučení: první verze se ve hře vůbec neprojevila, protože jsem ji nastavoval v `DrawSetting`, ale hra kreslí koule z `GameplayScreen`/`BackdropScreen`. Ověřuj výrazně přehnanou hodnotou, než začneš ladit.

Zbývá: verdikt majitele (verdict-eye). Hustotu rýh jsem neměnil, protože je sdílená všemi scénami.

---

## 2026-12-14 — #1373 krok 2: MonoGame 3.8.6.1 — desktop RDT-PC, Claude Code

- Hotovo: čtyři balíčky a šest manifestů `dotnet-mgcb` na 3.8.6.1; GL efekty GamePi překompilované. Obsah z 3.8.6.1 je totožný s 3.8.5, liší se jen číslo verze ve jménu readeru (69 desktopových souborů, 9 GL).
- Reflexí čtená pole (`_d3dContext`, `UseDebugLayers`, `_attribsDirty`, `_enabledVertexAttributes`) jsou ve všech třech platformách; IL metod, o které se opírají komentáře (spouště, vibrace na Androidu, OpenAL, divisory GLES, `Effect.ReadEffect`), je beze změny až na tokeny. Kontrola hlásí změnu tam, kde ji release notes uvádějí (`Matrix.GetHashCode`, `PlatformClear`, `SetRenderTarget`).
- WindowsDX 3.8.6.1 už netáhne Microsoft.NETCore.App 2.1.30: cíl `DropStaleRuntimePackFiles` (#714) nic neodebíral, smazán; publish má stejných 349 souborů. SharpDX 4.0.1 → 4.2.0 (bez Direct3D9 a Mathematics), v THIRD-PARTY-NOTICES.
- Neověřeno: telefon, Pi.

## 2026-12-14 — #1373 krok 1: oficiální dotnet-mgcb místo forku — desktop RDT-PC, Claude Code

- Hotovo: čtyři manifesty (Game, Testbed, MapEditor, Prazsky.Shaders) z `bad-echo-mgcb` 3.8.2.1 na `dotnet-mgcb` 3.8.5 (i editory). Bajtkód (DXBC) všech 61 efektů je totožný bajt po bajtu; jiná je hlavička MGFX 11.
- ⚠ Oficiální nástroj (3.8.5 i 3.8.6.1) píše za každý efekt nuly v délce efektu: 9,98 → 19,97 MB na disku, v zipu 1,54 → 1,58 MB.
- Textury: jiné jen mipmapy; písma `segoeui`/`icons` jinak zabalená, glyfy o pixel vpravo. Záběry: bez viditelného rozdílu.
- Zbývá: krok 2, MonoGame 3.8.6.1 (reflexe na privátní pole, GL shadery GamePi, telefon, Pi).

## 2026-12-14 — #1372 průlet menu nad sklem: šikmý pohled po kolmém — desktop RDT-PC, Claude Code

- Hotovo: #1372. Po sestupu a pohledu kolmo dolů (SLANT_FROM 0,68 blízké fáze) kamera couvne nahoru a ven středem strany na 45° od normály, 1,8× výšky blízko od středu desky, a pluje ±2,5 j. podél strany; ústup z toho stoupá. `GlassPass.Fly` skládá pózu pro obrazovku i testy. Blízká fáze 14 → 19 s, sestup DESCENT_SHARE 0,5.
- Cena: šikmý snímek je levnější než kolmý (Louka 17,1 → 13,9 ms, Neon City 19,3 → 16,5 ms, Ultra 3840×1500).
- ⚠ Šikmá čočka namíchaná ve vlastní výšce v ústupu klesla pod nízkou střechou přes okraj desky (Helix, Bolt); stoupá s výškou.
- Otevřené: verdict-eye.

## 2026-12-14 — #1368 Neon City: hrany desek azurová nahoře, purpurová dole — desktop RDT-PC, Claude Code

- Hotovo: #1368, volba majitele „obě barvy“. `RoundedBrush.EdgeTintTop`/`EdgeTintFoot` místo jednoho `EdgeTint`; Neon City bere `NeonLook.Cyan` a `Magenta`, patu zvedá `EdgeFootGain` 4 na světlo horní hrany (pata má čtvrtinu). Jen UI: koule a pohár beze změny.
- Vzorky (výsledek, 1920×1080): horní hrana (154,149,145) → (88,142,146), pata (70,63,56) → (125,59,104); Louka beze změny.
- ⚠ `scene=desert settings` bere dóm 13, ne oblohu kapitoly; kontrola ostatních scén přes jejich první level (`level=21 result`).
- Otevřené: verdict-eye.

## 2026-12-14 — #1369 Neon City: LED pásek místo pruhu přes okna — desktop RDT-PC, Claude Code

- Hotovo: #1369, volba majitele „tenký LED pásek“. `NeonStrip` v `City.fxh` (CityPS i CityFarPS): čára kontrastní barvy na hraně patra v parapetu mezi dvěma řadami oken, ±0,09 j., nejvýš 0,8 poloviny parapetu, takže nikdy nesahá na sklo; třetina věží, výška hashovaná a přichycená k nejbližší hraně řad boxu. Box-filtr přes pixel.
- Cena: 6,15 → 6,19 ms (Testbed, 7680×3000, tři páry).
- Otevřené: verdict-eye.

## 2026-12-14 — #1370 střešní prvky jen na volné střeše — desktop RDT-PC, Claude Code

- Hotovo: #1370. Buňky střechy pod vyšším boxem téže věže se zaberou dřív, než se losuje (`RisingOver` z `City.Plots`); stožár, talíře a 5G jen na nejvyšší střeše věže, stožáry jen na vrcholcích panoramatu (`Standouts`); neonové extra kusy jen klimatizace. Neon City na věž: talíře 1,60 → 0,23, 5G 0,88 → 0,14, stožáry 233 → 48 na město.
- ⚠ 42 % kusů stálo uvnitř vyšší části věže; `CityRoofOpenTests` to drží na nule.
- ⚠ Jen vzácnější stožáry by intru na střeše vzaly stožár v půlce neonových hodů; na vrcholcích ho má 12 z 12.
- Otevřené: verdict-eye.

## 2026-12-14 — #1371 mapa v menu z kapitoly scény — desktop RDT-PC, Claude Code

- Hotovo: #1371. Menu losuje mapu z kapitoly scény na obrazovce, jen z dohraných, přeskočených nebo zahájených levelů (`CampaignRules.MenuPreviewPool`). Zahájení se ukládá do `Progress.json` (`started`, nepovinné). Čerstvý profil: první level. Scéna bez odehraného levelu: jen ostrov a prázdné sklo. Úvodní scéna se losuje z odehraných kapitol; výběr na stránce Scéna přelosuje mapu.
- majitel: čerstvý profil první level, jinak nic.
- ⚠ Bez mapy zůstával renderer skla z minulé mapy a kreslil by se v identitě, u paty ostrova; teď `_glassHangs`.
- Návrat z levelu dává přednost jinému levelu kapitoly než právě hranému.

## 2026-12-13 — #1352 sklo nevytáhne kouli o celou kouli — desktop RDT-PC, Claude Code

- Hotovo: #1352, merge `aca0c9cb`. Řešení nenabídne buňku horní vrstvy, když by ji sklo vytáhlo víc než o dva poloměry (`ShotPlacement.MAX_GLASS_HAUL`); duch i kontakt se ptají stejně, slib ducha se zamítne týmž pravidlem.
- majitel: varianta (a), takovou buňku nenabízet.
- Sonda `--play`: haul BigTop 10,0 → 0,2, Ghost 3,7 → 0,1, Cube 3,7 → 0,0; vyčištění, průvěsy a rozsahy beze změny.
- ⚠ Vytažení je drift zasažené koule vůči desce, pro všechny buňky horní vrstvy stejné; mřížkové členy se odečtou.

## 2026-12-13 — #1367 kamera pádu pod trychtýřem — desktop RDT-PC, Claude Code

- Hotovo: #1367. Pohled čte podíl trychtýře vyhlazený (`LOOK_SHARE_TAU` 0,2 s); syrový `FunnelShare` u spodní hrany (`KILL_FADE`) strhl cíl z osy během jednoho snímku. Neon City 35 → 8 rad/s², louka 67 → 8.
- `DropFunnelFlight` létá skutečný pád (skupina z dodaného levelu, `DropFocus`, kinematika, 75 Hz akumulátor); `DropFunnelTests` drží < 15, s mutací 35,5 (padá).
- ⚠ Kamera pádu se měří na skutečném pádu malé skupiny mimo osu; na ose a bez rotace se třes neukázal.
- Otevřené: verdict-eye.

## 2026-12-13 — #1367 #1368 #1369 #1370 #1371 #1372 poznámky majitele: kamera pádu, Neon City, menu — desktop RDT-PC, Claude Code

- Hotovo: šest poznámek, šest issues, jen založeno. Kamera pádu se třese (#1367), šedé okraje desek v Neon City (#1368), pruhy přes okna (#1369), střešní prvky v nástavbách a jejich počet (#1370), mapa v menu z kapitoly scény a jen z dohraných nebo zahájených levelů (#1371), šikmý pohled v průletu nad sklem (#1372).
- #1371 nahrazuje pravidla #249 (scéna nepatří mapě) a #266 (jakýkoli odemčený level); komentáře jsou na obou.
- ⚠ Okraj desek v Neon City je šedý, protože akcent bere zadní světlo ze zenitu oblohy (hnědá zatažená noc) a scéna nemá vlastní rig. Změřeno (145, 141, 138), louka (136, 148, 160).
- ⚠ Uložená hra nezná „zahájený“ level, jen dohraný a přeskočený. `Stats.json` se zpět číst nesmí.
- ⚠ Střechy se zdobí po boxech, ne po věžích. Mřížka neví o patrech, která na střeše stojí.
- Otevřené: všech šest čeká na převzetí.

## 2026-12-13 — #1364 hudba Flash, všech 70 míst — desktop, Claude Code

- Hotovo: všech 70 míst sedmi kapitol hraje majitelův výběr z ACE Music V1 Flash (merge c67071db až po juggler). Odkaz „ACE Music“ je na About, v README a v patičce webu. Generátor je `Tools/Generation/generate-music-flash.py`.
- majitel: smyčky 2–3 min ze 4min renderu, dva kandidáti na místo, žánr, tempo a tónina místa zůstávají. Surf, disco a juggler šly do druhého kola.
- ⚠ Flash umí praskat. Měřením se to najít nedá, pozná to jen ucho.
- ⚠ Místa se stejným zadáním potřebují vlastní seedy (frenchhouse-01/-02 dostaly stejné nahrávky).
- ⚠ Smyčku, kterou kodek vytlačí nad +1,05 dBFS, je potřeba ztišit (`bake.trim_db`, nemonotónní, zkoušet). Když cvaká ve švu, otočí se o celé takty. Test rezervy teď hlídá `ember-punk-01`.
- ⚠ Druhá relace pracovala v hlavním checkoutu. Já jsem v něm přepínal větve, a teprve u posledních merge jsem přešel na vlastní worktree.
- Otevřené: poslech ve hře, dekódování na Pi.

## 2026-12-13 — #400 průchod 26 (kolize #1345, #1362) — notebook ThinkPad, Claude Code

- Tři čtenáři (Sonnet) přečetli kód kolizí, každý nález jsem ověřil v kódu.
- Opraveno:
  - kameny Marsu stojí na nakreslené zemi (asi 5 % jich viselo nad krátery nebo vězelo v jejich okrajích);
  - zem lesa se bere z mřížky (pole se od ní liší až o 0,37);
  - stan na Potato: koruna, obruba a řady sedadel tak, jak jsou nakreslené;
  - mřížka bez věží nemá neviditelný prstenec;
  - stráže v `Drawn` a `TryRockSolid`;
  - zastaralé dokumenty.
- Přijato a zapsáno: struska sopky (až 1,35), vzdálený prstenec za 494, přestavba kolizí při změně kvality v každé scéně.
- ⚠ Zem polární záře je přesné pole; jemná mřížka (0,75) to nepozná, hrubá za 180 ano.

## 2026-12-13 — #1362 zem Marsu za mýtinou — notebook ThinkPad, Claude Code

- CPU kopie `MarsHeight`: `OffworldGround.MarsGround` (krátery, mare, balvany, oblázky, mesy, velké krátery), sonda `HeightProbe` v `Mars.fx`. `mirrorcheck scene=mars` PASS 0,000106; dvě mutace FAIL (0,45 a 0,50).
- Kolize Marsu stojí na nakreslené mřížce (`MarsBackdrop.DrawnGround`, 360 přes 1000) do `FAR_RADIUS`. `collidercheck` PASS, z 64 střel za mýtinou 1 ztracena (dřív 16).
- ⚠ Bez cache vrcholů trvala stavba u ostrova 87–110 ms; s ní 57–61. Daleká část 150–160 ms v 17 snímcích, stejně jako u Měsíce.
- ⚠ Mřížka 256 (Low) se od 360 liší až o 1,7 u balvanu (jeden bod z 800 přes jednotku).
- Kameny zůstávají jen v mýtině; dál by mohly stát na `MarsGround`.

## 2026-12-13 — #1345 kolize: Měsíc, outback, savana, polární led, tropy, sopka, Mars, mřížka, Potato — notebook ThinkPad, Claude Code

- `collidercheck` PASS: Měsíc, outback, savana, polární led, tropy, sopka, mřížka; Mars jen mýtina do 90 (chybí CPU kopie `MarsHeight`).
- Potato: zem z téže `GroundGrid` jako síť; mřížka, stan, města, jeskyně z vlastních sítí; rostliny ne (sloupy a bloby).
- ⚠ Kopjový balvan visel nad mezerou: `TryRockSolid` ho protáhne do země.
- ⚠ Útes outbacku je jedna vzdálená ploška: test země pod ní nepouští (`OnACliff`).
- ⚠ Trojúhelníky (kužely sopky, prstenec mřížky) `collidercheck` nezkouší: `VolcanoConeSolidsTests`, `GridSolidsTests`. Báze z `tangent × radial`, jinak zrcadlo.
- ⚠ V laguně kulička klesne pod vodu bez šplouchnutí; voda a moře čekají na majitele.
- Zbývá: Mars za mýtinou, moře.

## 2026-12-13 — #1345 kolize scenérie, les — notebook ThinkPad, Claude Code

- **Hotovo (les):** zem pod náspem a k tomu les jako v Polární záři (koruny smrků, kmeny porostu, souše, balvany, pařezy). Přibyly kmeny listnáčů po rozvětvení (1,1 násobek poloměru), pět sloupů lamp a stožár turbíny.
- **Les podle kvality:** High/Ultra má o 400 stromů víc. `ForestSolids.Of(…, fine)` bere seznam té kvality a level po změně řádku Quality kolize přestaví (`SceneFineMeshes` ve `FollowSceneChange`).
- **Ověřeno:** `collidercheck` PASS při `finemeshes=0` i `1`. Hra v lese postaví 646 statických těles na High a 327 na Medium. Pět mutací padlo.
- ⚠ `scene=` v Game nepřebije scénu levelu; pro jinou scénu použij `levelfile=` s upraveným `"scene"`.
- **Zbývá:** Měsíc, outback, savana, polární led, tropy, sopka; Mars (nemá CPU zrcadlo); moře; cesta Potato.

## 2026-12-13 — #400 průchod 25 (úzký) — notebook ThinkPad, Claude Code

Tři čtenáři (Sonnet) dostali kód sloučení od průchodu 24, která neměla vlastní kontrolu: #1354, #1355, #1357, #1358, #1351, #1352, #1347, #1329, quiet-capture. Opraveno (větev `400-pass25`):
- průchody sítí řezané na prvních 48 v pořadí procházení → `EvenSample` (rovnoměrný vzorek), cíl kamery z těžiště všech;
- padající koule v pásmu sítě totéž;
- pod hlavním menu modré čočky zamrzlé → bez modré;
- jiskry po prohře na míče;
- rozmazání koulí pod pohledem na hlaveň;
- quiet-capture přehlédl poslední snímek běhu, který skončil sám;
- komentář v ColliderCheck.

⚠ Odmítnuté spuštění bez značky bezobslužného běhu čeká na skryté ploše na okno se zprávou: není to visící proces.

Neopraveno: tvrdé zabití quiet-capture nechá hru běžet na skryté ploše (job object by pomohl).

## 2026-12-13 — #1357 alarm čáry na okrajích obrazovky a klávesnice — notebook ThinkPad, Claude Code

Hotovo (větev `1357-line-siren`): během okna záchrany se okraje obrazovky a levý a pravý okraj klávesnice pomalu nadouvají červeně. Je to analogová „siréna“ 1,4 s mezi 0,35 a plnou silou, s náběhem 0,6 s a doběhem 0,3 s. `LineAlarm` (čistý, testy) drží jeden takt; `HoldLineDanger` drží zvuk řezání i alarm na stejných snímcích, včetně čekání na střelu a pohledu na hlaveň. Na klávesnici zůstávají Space a F1–F4. Ověřeno snímky v Neon City (okraj v okně, po záchraně bombou pryč), 4379 testů, mutace padají.

⚠ Dva starší zdrojové testy (ClusterLineWatch, RealTimeSource) hledaly přímé `Game.Audio.HoldLineCutting`; přesměrované na helper.

Zbývá: verdict-eye (síla červené); klávesnice jen v testech, na G513 neviděna.

## 2026-12-13 — #1355 barvy laserové sítě — notebook ThinkPad, Claude Code

Hotovo (větev `1355-net-colours`): síť má tři barvy. Tmavá se celá rozsvítí světle modře pro nejbližší padající uvolněnou kouli, červená zmodrá jen kolem každé padající koule a kolem řezu clusteru je žhavá (oranžová → žlutobílá). `LaserNetSpots` (bez zařízení) plní jedno pole 12 bodů (8 řez, zbytek padající, obojí rozprostřené farthest-point výběrem), `LaserGrid.fx` i Potato port je čtou per pixel ve světových souřadnicích; čočky emitorů svítí stejnou modrou. Ověřeno snímky v Neon City (tmavá síť modře při průletu bloku, žhavý řez v beatu prohry), 4371 testů, mutace padají.

⚠ Modrý strop skla po velkém uvolnění je na mainu taky, není z téhle změny.

Zbývá: verdict-eye; GL (Pi, Android) neviděno.

## 2026-12-13 — #1352 skleněná zásuvka horní vrstvy, změřeno — notebook ThinkPad, Claude Code

- Hotovo (měření, bez změny hry): `AttachBallToStructure` vrací, jak daleko od klidové polohy u skla začíná zásuvka nové kuličky v horní vrstvě (`CeilingSocketGap`). Hodnotu vypisuje `logshots` a play probe ji má jako sloupec `haul` s příznakem `HAUL` (od jedné kuličky).
- Změřeno na 70 levelech v1.0 × 8 rozdání: 348 přistání v horní vrstvě, medián pod 0,1. 13 přistání začalo dál než půl kuličky, 7 dál než celou kuličku. Nejhorší je BigTop (9,96), dál Cube a Ghost (3,7), Key (1,6) a Chest (1,04).
- ⚠ Klidová poloha u skla leží o jednotku výš než místo v mřížce (`CLEARANCE` 2 proti 2R). Test, který položí kuličku na místo v mřížce, proto naměří 1, ne 0.
- Zbývá: rozhodnutí majitele mezi (a) nenabízet takovou buňku a (b) nechat to být (`owner-decision`).

## 2026-12-13 — #1354 síť v záběru při prohře, jiskry z každé řezané kuličky — notebook ThinkPad, Claude Code

- Hotovo: `LineLossCinematic.Begin` dostává bod sítě, kde jí shluk prochází, a nejnižší kuličku. Objektiv stojí nad sítí a couvá, dokud se oba body nevejdou do záběru, nejdál `LENS_REACH` (24, tedy nad kamenem ostrova). Když se oba nevejdou, zůstane síť u horního okraje záběru. Jiskry vyrábí `LineSparkField` (pool 96, 26/s z každé kuličky, strop 4×) z každé kuličky shluku v síti, už během okna na záchranu a i pod stránkou FAILED. Seznam kuliček v síti vzniká v tom samém průchodu shlukem (`WalkCluster`).
- Ověřeno: `LineLossFramingTests` a `LineSparkFieldTests` (obojí s mutacemi), 4361 testů prošlo. Záběry z Neon City a Meadow na mělkém i hlubokém přetečení (až 16 jednotek pod sítí). Jiskry stojí 0,06 ms za snímek na APU.
- ⚠ Kulička na krčku z jedné kuličky se pod velkou zátěží natáhne tak, že síť protne mezeru mezi kuličkami a nevzniknou žádné jiskry. To je fyzikálně správně.

## 2026-12-13 — #1358 svět stojí pod pohledem na zásobník — notebook ThinkPad, Claude Code

- Hotovo: `WorldHeldByGlance` hradí všechna volání, která hýbou světem (krok, řez, výbuchy, červí díra, šmouhy, jiskry), jako držené uvolnění, ne časovou škálou; hodiny sítě stojí s ním, zvuk řezání se drží. Ve hře (Diabolo, `shotsleft=4`): střed a nejnižší koule shluku na začátku a konci držení stejné na čtyři místa.
- majitel (poznámka 12-12): jeho pozdější pravidlo nahrazuje #1292 („pohyb kamery v tempu hry, ne zmrazení“).
- Otevřené: verdikt rukou; scéna a hudba běží dál (rozhodnuto takhle, v issue).

## 2026-12-13 — #1351 závěrečná salva v barvách levelu — notebook ThinkPad, Claude Code

- Hotovo: prázdné pole (každé vyčištění) bere barvy ze sčítání při stavbě levelu (`_startingBallsOfType`, `MagazineDeal.Draw`); výchozí čtyři jen u mapy bez jediné hratelné kuličky. Ověřeno skriptem: azurová plachta, jedna rána, 29 koulí salvy, všechny azurové. Čtyři testy, mutace shodí dva.
- ⚠ GameplayScreen se do testů nepřekládá: logika, kterou má test držet, patří do knihovny.

## 2026-12-13 — #1359 Spyglass přes rozpočet Low přijat — notebook ThinkPad, Claude Code

- majitel: „Nevadí, že je trochu přes budget“ — Spyglass na referenčním APU na `Low` 16.14–16.40 ms proti 16.1 zůstává; prstence ani sněžení se kvůli němu neztenčují.
- Zapsáno do `quality-measurements.md`, `mountains.md`, `ball-styles.md` (tam stálo „0.2 ms uvnitř“ z doby před prstenci) a do lekcí Spyglass v `levelgen-design-lessons.md`. #1359 zavřeno: louka ponechána, hora přijata.

## 2026-12-12 — #1359 #1299 #1282 #1324 #592 referenční APU, druhé kolo — notebook ThinkPad, Claude Code

- Hotovo: **louka +0,30 ms na Low = kytky čtené ve středu buňky** (f67fada3, #1340): noise driftu podruhé, +100 ze 1 368 slotů `MeadowReducedPS`. Zůstává, je v rozpočtu. Mrtvý test stojících kytek na Low program zdvojí (3 580 slotů), ale nestojí nic.
- APU: dělení listových programů (#1299) −0,2 až −0,3 ms na Medium i Low. Prolínání stromů v Auroře (#1282) +0,22 na Low a +0,12 na Medium. Skleněný průlet menu na Medium (#1324) 28,4 ms proti 24. Ambience (#592) na hlavním vlákně 0,5–1,8 ms.
- ⚠ Velikost shaderu bez buildu: `D3DCompileFromFile` z `d3dcompiler_47.dll` s příznaky `(1<<15)|(1<<12)`, spouštět ze složky `Meadow/` kvůli `../` include.
- Otevřené: #1359 hory, `owner-decision` (Spyglass, sníh na Low, nebo přijmout).

## 2026-12-12 — #1359 #1323 referenční APU: Low na sedmi scénách v1.0, logo na Medium — notebook ThinkPad, Claude Code

- Hotovo: Low od 26. 11. (e80baa3a) proti a1f97edf. **Hory přes rozpočet** (Spyglass 16,2–16,4 ms), hlavně kvůli novým kruhům v levelu. **Louka zdražila o 0,30 ms v kódu z 10. 12.** (mezi 979678f1 a a1f97edf). Zbytek kódu za dva týdny dělá +0,07. Logo z #1323 na Medium nestojí nic (+0,12/−0,01). Tabulky jsou v #1359, #1323 a `quality-measurements.md`.
- ⚠ Úroveň měřená pozdě ve sweepu ukáže nafouknutý krok i s `-ByLevel` (Pendulum +0,37, sám +0,14). Zapsáno ve skillu `benchmark`.
- ⚠ `levelfile=` se starým souborem levelu oddělí cenu levelu od ceny kódu bez nových buildů.
- Otevřené: #1359 další kolo na Amphoře (příkaz je v issue, ~45 min notebooku), pak co vrátit.

## 2026-12-12 — #1360 hudební model ACE Music V1 Flash proti 2B turbo — desktop RDT-PC, Claude Code

- Hotovo: model od autorů ACE-Step (z 11. 12.) běží na 6900 XT přes jejich binárky s Vulkanem, asi 2 min na 2 min hudby, ~12 GB karty. Instalace je mimo repo v `AI\acemusic`. Pět zadání z #1087, slepá stránka a měření jsou v #1360.
- ⚠ Tempo a tóninu psané jen do textu zadání nedodrží (0 z 15). Musí jít jako volby `bpm`/`keyscale`, které `generate.py` neumí předat (obal `scripts\gen.py`).
- ⚠ `measure-music.py` bere všechno, co začíná na `ember`, jako referenci.
- ⚠ YuE2 byl v revizi z 11. 11. odmítnut neprávem: jednotlivcům povoluje prodej výstupů (opraveno v #1087).

- majitel (13. 12., naslepo): Flash lepší ve všech pěti zadáních, „to se nikdy dříve nestalo“; zní profesionálněji a lidštěji, není repetitivní, vyvíjí se. #1360 zavřené, článek na blog je #1363 (`priority-low`).

- majitel (13. 12.): na Flash přejít; nejdřív přegenerovat hudbu sedmi kapitol verze 1.0, další až s novými kapitolami; v About zmínka i odkaz.

Otevřené: #1364, v dalším sezení.

## 2026-12-12 — #1329 načítání na notebooku: zvukový engine na vlastním vlákně — notebook ThinkPad, Claude Code

- Hotovo (bcb15320): na referenčním APU trvalo načítání 5,9–6,1 s a konzole na 1,05 s zamrzla u tří čtvrtin pruhu. Nebyly to scény, ale první zvuk: MonoGame při něm zakládá XAudio2 a budí výstupní zařízení. Po pár sekundách ticha to trvá 0,93 s, tedy při každém startu. `AudioBackend.StartEngine` ho teď zakládá vedle scén a `LoadContent` vlákno připojí před `AudioDirector`. Výsledek: 4,70–4,74 s, nejdelší čekání je sopka 0,45 s jako na desktopu. Čísla jsou v #1329 a `loading-screen.md`.
- ⚠ Engine MonoGame vzniká bez zámku: žádný zvuk před připojením vlákna.
- ⚠ Zvuk ověříš bez reproduktorů: ztlum výstup a čti měřič relace procesu (Core Audio, `IAudioMeterInformation`).
- Otevřené: desktop s touto změnou neměřen; Pi a telefon beze změny.

## 2026-12-12 — #1278 Neon City: Ghost, Tetra, Twist a Weave povýšeny — desktop RDT-PC, Claude Code

- majitel: v1.0 levely dohratelné **bez power-upů**; sklo zůstává (#1263).
- **Ghost**: „dobrý“, ke konci kapitoly. Rozpočet 41.
- **Tetra** (čtyři kostky): středně těžká, do půlky kapitoly. Rozpočet 33.
- Skupiny u kotvy: `Research/Level-Length/anchor-groups.py`.
- Cabinet → **`Twist`**: stuha v kruhu se třemi půlzákruty, visí za celý horní okraj. „Velmi dobrý, riziko zhoupnutí do sítě.“ Rozpočet 38, sklo 16.
- Giza (loterie) → **`Weave`** (13. 12.): hyperboloid z rovných nití, teplé a studené. „Velmi zábavný, spíše náročnější.“ Rozpočet 43, sklo 11.
- Globe (prohrává 11 ze 16 u čáry, 8 barev, obrázek Země) → prototyp **`Orb`**: otevřená klec ze sedmi poledníků (červená, bílá) a dvou rovnoběžek (námořnická, azurová). Vstup Globe 35, sklo 7.
- Cube (prohrává 10 ze 16, 9 barev) → prototyp **`Spiral`**: čtvercový trychtýř, který se při zužování stáčí; zlaté a půlnoční panely. Vstup Cube 37, sklo 7.
- Otevřené: `orb.cmd`, `spiral.cmd`; pořadí kapitoly.

## 2026-12-11 — #1278 Knot povýšen, Poušť hotová — desktop RDT-PC, Claude Code

- Vlastník: zábavný, tvar dobrý („propletené párky“), komplexní a přitom nevelký; nožička se prohoupne skrz čáru a on zbytek odstřelí do 3 s; jasný tvar dává orientaci. „Hra o čase a prostoru, o pohybu kanonem, ne jen o míření“ — zapsáno v `levels-and-campaign.md` („What the game is“).
- **Hotovo:** `Knot()` je torusový uzel (3,4) z prototypu (`KNOT_P`/`KNOT_Q`, tabulka `KNOT_INKS` z `knot-inks.py`, `KnotInFours` pryč). Rozpočet **25**, sklo po 6 (jeho 17, 21 → 19 + 6; probe 19 + 3). Probe při 25: 19 (14–22), 0 bez koulí, 0 na čáře.
- **Poušť je celá překreslená** (Rope zůstal). Otevřené: #1342; další kapitola podle vlastníka.

## 2026-12-11 — #1278 Knot ve čtyřech, prototyp (boss Pouště) — desktop RDT-PC, Claude Code

- Dodaný Knot: trojlístek (2,3), 325 koulí, 3 barvy, 12 skupin, 11 ran (9–17), 0 na čáře — na bosse krátký a bez napětí.
- **Hotovo:** prototyp `KnotFours`: torusový uzel (3,4), visí ze čtyř vrcholů, 24 oblouků ve 4 barvách (červená, zlatá, modrá, bílá); tabulku barev řeší `Tools/LevelGen/knot-inks.py` nad změřeným grafem dotyků (36 dotyků, žádné srůstání: 24 skupin). Trubka 1,0: 408 koulí, 19 ran (14–22) při 22, 0 z 16 bez koulí, 0 na čáře, swing 3,4, sag 0/5 (dipne 0,45 pod čáru a vyprostí se). Trubka 1,15: 564 koulí, 22 ran, ale swing 0,7. Výška pole na vzdálenost od čáry nemá vliv. Vstup Knot 22 (dřív 50), sklo po 6.
- Otevřené: verdikt (`knot.cmd`), pak povýšení — Poušť tím hotová.

## 2026-12-10 — tiché focení na skryté ploše — desktop RDT-PC, Claude Code

Majitel: Testbed nebo hra mu občas vezmou ovládání a vykreslí se navrch. Proto `Tools/quiet-capture.ps1` teď spouští program na vlastní ploše, která se nikdy neukáže (`CreateDesktop`, `lpDesktop`). Okno se neobjeví a klávesy ani klik ho nezasáhnou.

- Snímek Testbedu odtud je bajt po bajtu stejný jako z viditelného okna.
- `BS3D.exe` dostane `mute` a `windowed`, pokud je argumenty samy nejmenují. Bez nich hrála hra do reproduktorů přes celý panel.
- `-Visible` vrací staré chování.
- Neměřeno: cena snímku na skryté ploše. Skripty `benchmark.ps1` a `tier-matrix.ps1` dál klikají do titulku: jen když je majitel pryč.

## 2026-12-10 — #1348 louka tmavší, stíny výraznější, bez mlhy — desktop RDT-PC, Claude Code

Poznámka majitele ke stínům #1340: louka přesvícená, stíny by mohly být tmavší, vzadu jakoby mlha.

- **Tráva** má dvě třetiny albeda. `AmbientStrength` 0,4 (bylo 0,7). Stín pod stromem klesl z 0,42 na 0,29 osluněné trávy.
- **Ambient sám dělá málo**: korunu osvětluje slunce skrz listí.
- **Opar** `HorizonHazeDistance` 1100 (bylo 580). Vzdálené kopce byly krémové, teď jsou zelené (sytost 0,36 → 0,48).
- **Pi** si nechává 580 (`MEADOW_HAZE_REACH`): jeho zem končí na 480. Test to drží a byl viděn selhat. Tmavší trávu Pi bere taky.
- **Nevzato, čeká na majitele**: silnější stíny (0,97 / koruna 0,75) by daly 0,22.

Poučení: záběry beru na skryté ploše (`CreateDesktop`, `STARTUPINFO.lpDesktop`). Jsou pixel po pixelu stejné a okno majiteli nevyskočí.

## 2026-12-10 — #1340 čmeláci po kontrole — desktop RDT-PC, Claude Code

Nezávislá kontrola merge `6524bd1e` (Sonnet) nenašla pád, NaN ani skok mezi pobytem a letem. Našla tři menší věci a ty jsou opravené:

- **Ležící hlava:** čmelák u ležící květiny teď sleduje sklon země (`FlowerGroundSlope`, vytažené z `MeadowFlowersVS`; `Meadow.xnb` se tím nezměnil, md5 před i po stejné).
- **Kolize soli:** návštěva 1 četla `seed2`. Sůl je teď `visit + 8.0`.
- **Volba buňky:** 4 bity dávaly krok −1 v poměru 6:5:5, teď je to 5 bitů.

Dva testy jen připínají zdrojový text a teď to o sobě říkají. Mutace 15 z 15.

## 2026-12-10 — #1347 kulička na svahu se kutálí dolů — desktop RDT-PC, Claude Code

Poznámka majitele k verdiktu #1344: kulička vystřelená do svahu se vykutálí nahoru a zůstane stát.

- **Příčina:** `SceneColliders.Hold` bral stálý odpor 0,4 g z celé rychlosti, takže zastavená kulička držela na svahu do 34°.
- **Hotovo:** odpor 0,06 (drží do 4,8°) a kvadratický odpor `ROLLING_DRAG` místo exponenciálního. Smyk se tak brzdí silně a kutálení dolů slabě. Sedadla šapitó (`SceneSolids.Steps`) drží dál s 0,4.
- **Testy:** tři nové v `SceneCollidersTests`, mutace 5 z 5. `collidercheck` má řádek `at rest`: na svahu přes 6° dřív leželo 47, 25 a 42 z 96 kuliček, teď 1, 1 a 0 (ta na louce leží na kameni).
- ⚠ Kuličky se teď kutálejí dlouho: polovina usne za 4 až 19 s, poslední až za minutu. Jeskyně: většina pláže je strmá, kuličky sjedou do jezera, test na to upraven.

## 2026-12-10 — #1340 čmeláci na květinách — desktop RDT-PC, Claude Code

Sedmý řez #1340, větev `1340-bees`: na velkých stojících květinách blízko objektivu sedí čmeláci, High a Ultra (`MeadowBees`, `Meadow/Bees.fxh`).

- Žijí v buňkách velkých květin (do 20 j.). Na květu se vznášejí, sednou, lezou po kruhu a za 0,8 s přeletí na sousední, který stojí. Hlavu květu počítají funkcemi květin (`FlowerStemLength`, `FlowerBend`, `FlowerFace`), proto ty tři funkce. Tělo je elipsoid na čtverci natočeném ke kameře, křídla ditherovaná.
- Podíl 0,5: při 0,3 byl v nízkém záběru jeden nebo dva.
- Cena v Testbedu +0,01 až +0,03 ms. Mutace 12 z 12.
- majitel (stránka 12-10): #1344 OK, poznámka o kuličce zastavené na svahu jde do vlastní issue; #1340 stíny OK, chce tmavší stíny a méně přesvícenou, zamlženou louku; `1340-slunce` bez odpovědi.
- Otevřené: verdikt `odpovedi/1340-vcely` (stránka v10); dva čmeláci občas sedí na jednom květu.

## 2026-12-10 — #1340 pyl ve slunci — desktop RDT-PC, Claude Code

Šestý řez #1340, větev `1340-pollen`: pyl a semínka ve vzduchu kolem objektivu, High a Ultra (`MeadowSceneConfig.Pollen`).

- Je to částice sněhu: sdílený buffer a vlastní klon `Snow.fx`, kreslený po shluku. `Snow.fx` umí dvě nové věci: částice ukotvené ve světě (`SnowConfig.Anchored`) a záři v protisvětle v jejich odstínu (`Scatter`). Pro sníh jsou obě vypnuté; snímky hor a polární záře před změnou a po ní se shodují do pixelu.
- ⚠ Jantarová jiskra proti azurové obloze se smíchá do bílé, nad trávou a ostrovem zůstává zlatá.
- Cena: Testbed +0,01 ms u dvou kamer, ve hře stejné časy jako main.
- Po revizi (`1340-pollen-review`): na telefonu se pyl nekreslí, stejně jako zbytek #1340. GL program `Snow.fx` je bajt po bajtu ten před pylem. Záře se řídí mraky (`CloudSunlight`), pod zataženou oblohou má 0,55 jako slunce na zemi. Mutace 12 z 12.
- Otevřené: verdikt `odpovedi/1340-pyl` (stránka v9). Ve stínu stromu a ostrova pyl září dál, protože nečte stínovou mapu.

## 2026-12-10 — #1340 vážky nad vodou — desktop RDT-PC, Claude Code

Pátý řez #1340, větev `1340-dragonflies`: nad rybníkem a potokem loví vážky, High a Ultra (`MeadowDragonflies`, `Meadow/Dragonflies.fxh`).

- 22 vážek, každá podle svého indexu: 8 kolem rybníka, zbytek podél potoka. Visí, za 0,35 s přeletí k dalšímu bodu a zase visí. Body se losují z indexu a čísla kroku, takže se nic nesleduje mezi snímky. Každý bod je nad vodou, testy hlídají meze.
- ⚠ Membrána křídla ze třetiny pixelů v bledé šedi vypadala zblízka jako papír. Pětina pixelů v šedi už je skleněná, voda prosvítá.
- Cena: Testbed 0,00 ms u čtyř kamer (i nad rybníkem, kde je jich pět v záběru), ve hře stejné časy jako main.
- Kontrola po sloučení: nos se na začátku přeletu otočil v jednom snímku. Teď se na další přelet natočí v posledních 0,25 s visení. Testy čtou výšky nad vodou a nejširší břeh ze zdroje (8 mutací z 8).
- Otevřené: verdikt `odpovedi/1340-vazky` (stránka v8); zblízka je hlava plochý kotouček ze dvou pásů.

## 2026-12-10 — #1340 kontrola květin a motýlů — desktop RDT-PC, Claude Code

Větev `1340-meadow-review`: opravy podle dvou kontrol (agenti Sonnet) po sloučení květin a motýlů.

- Motýli: nos se už neotočí o půl kola za snímek (široká smyčka je vždy o 0,3 j/s rychlejší než malá), výška nad kreslenou zemí nebo vodou (`ButterflyGround`), mapa stínu výsadby, znaménko zdvihu těla.
- Květiny: pole a 3D květiny se ptají jedním testem `MeadowFlowerStands`, kde květina stojí. Odmítnutá si nechá barvu, takže v blednoucích pásech u cesty, u dubu a na březích potoka už nemizí. Jetel má stonek až do hlavičky.
- ⚠ Test v poli na každém pixelu buňky stál +0,30 ms nejdražší vteřiny intra. Omezený na pixely růžice je zadarmo.
- ⚠ Kontrola tvrdila, že `FLOWER_LIFT` z-fightuje. Nemá pravdu: hloubka mezi rovinami je h/sin θ, ne h·sin θ.
- Otevřené: dvojí čtení driftu stojí 0,08 až 0,18 ms na všech stupních; nechané, změřené v `docs/scenes/meadow.md`.

## 2026-12-10 — #1340 motýli nad loukou — desktop RDT-PC, Claude Code

Čtvrtý řez #1340, větev `1340-butterflies`: nad loukou poletují motýli, High a Ultra (`MeadowButterflies`, `Meadow/Butterflies.fxh`).

- Buňky 6 j. kolem kamery do 80 j., aby byli vidět i z herní kamery. Víc motýlů je tam, kde je víc květin: `MeadowFlowerDrift` je vytažený z `MeadowFlowerIn` a efekt se přeložil na stejné bajty. Druhy bělásek, žluťásek a oranžový; let i mávání jsou funkce času, nic se nepamatuje.
- ⚠ Oranžová (0,90; 0,42; 0,07) po tónování na slunci zežloutla. Teď je mezi mákem a pryskyřníkem louky.
- Cena: Testbed 0,00 ms u tří kamer, ve hře stejné mediány ve třech párech.
- Otevřené: verdikt `odpovedi/1340-motyli`; motýl proletí keřem nebo balíkem, který mu stojí v cestě.

## 2026-12-10 — #1340 květiny ve 3D — desktop RDT-PC, Claude Code

Třetí řez #1340, větev `1340-flowers`: velké květiny louky stojí do 20 jednotek od kamery na stoncích nad stébly, High a Ultra (`MeadowFlowers`, `Meadow/Flowers.fxh`).

- Je to tatáž květina jako malba: jeden hod `MeadowFlowerIn` pro pole i pro 3D, obrys `MeadowFlowerEdge`, barva `MeadowFlowerColor`. Do 11 stojí, do 16 si lehne na malbu, do 20 se rozplyne; pole maluje velkou květinu až od 16.
- ⚠ Hod četl drift a skvrnu druhu po pixelech, takže květ na okraji skvrny byl napůl jiný druh. Teď se čte ve středu buňky (pár květin změnilo druh).
- Cena: Testbed +0,03 až +0,04 ms, ve hře hraní +0,12 ms, nejdražší vteřina úvodu 12,50 ms.
- Otevřené: verdikt `odpovedi/1340-kvetiny`, otázka velikosti (největší mák 1,7 j.).

## 2026-12-10 — #1340 kontrola stébel — desktop RDT-PC, Claude Code

Kontrola po sloučení stébel našla vadu a tři nepřesnosti, vše opraveno na větvi `1340-blades-review`.

- ⚠ Na konci pásma stébla mizela celá: náběh pásma byl ve „kolik se drží“, takže pás zmenšování se zúžil na milimetry. Náběh teď škáluje velikost každého stébla. Test počítá vzorec shaderu pro všech 256 hodů.
- Ořez má rezervu (měřítko + 1) × dosah, pásmo se vynechá až nad dosahem plus nejvyšším převýšením louky v něm (`Rise`).
- Ztmavení drnu podle toho, kolik stébla z pohledu kamery skutečně zakrývají; herní pohled je jako bez stébel.
- Cena: herní kamera v Testbedu +0,15 ms (dřív +0,11), ve hře nejdražší vteřina úvodu 11,3 ms.

## 2026-12-10 — #1340 tráva ve 3D — desktop RDT-PC, Claude Code

Druhý řez #1340: stébla trávy u kamery na High a Ultra (`MeadowBlades`, `Meadow/Blades.fxh`), tři pásma buněk pevných ve světě, hustota jedna lomeno vzdálenost do 48 jednotek. Na OpenGL ES se nekompilují.

- Cena na Ultra (Pennant, 3840×1581): hra +0,08 ms, nejdražší vteřina úvodu 10,7 → 11,2 ms. V Testbedu nízko nad loukou +0,70 ms.
- ⚠ Stébla musí stát na vykreslené zemi (`CoarseGridHeight` + `PatchWeight`), ne na funkci pole: jinak visí nebo jsou zabořená o desetiny.
- ⚠ Ve stínu četla stébla jako černé strniště proti sametu trávy mezi nimi. Pomohlo světlo oblohy u kořene a ztmavení drnu pod stébly (`BladeSward`).
- ⚠ Pevná rezerva ořezu nestačila nízké kameře, stébla u spodního okraje mizela. Rezerva je teď měřítko projekce krát `BLADE_REACH`.
- Na stránce s verdikty (`odpovedi/1340-stebla`).

Otevřené: 3D květiny (malované stébla u kamery zakryjí).

## 2026-12-10 — #400 průchod 24 — desktop RDT-PC, Claude Code

Úzký průchod: sloučení od průchodu 23 bez vlastního čtení (#1334, #1338, #1342, androidí #1335, #1336, #1341), tři čtenáři Sonnet, každý nález ověřený v kódu.

- Čisté: #1335, #1336, #1341; #1338 až na zdůvodnění, které na cestě Potato neplatí (tam kolize ani postavy balíků nejsou).
- #1334: při záchraně u čáry zvuk skočil o 16 dB a výšku najednou místo dohasnutí, při čekání na střelu ve vzduchu síť ztichla. Nový test čte zámek zbraně a čekání (selhal na třech mutacích).
- #1342: dokumenty tvrdily kop 8 jednotek za sekundu „jako ve hře“; hra posílá 12 (`Stronger`).
- ⚠ Vyvráceno: „zbraň zamčená po záchraně během dropu“. Během převzetí kamery se nestřílí vůbec.

Otevřené: testy roztažení #1342 vynechávají sokety přistálé koule (zapsáno na #400).

## 2026-12-10 — #1340 stíny Louky: opravy po kontrolním čtení — desktop RDT-PC, Claude Code

Kontrolní čtení sloučeného `b3b9c29c` (Sonnet, jen čtení) nenašlo chybu v mapě stínů ani v jejím předání shaderu. Opraveno:

- ⚠ Tvrzení „Scattered je původní počasí do poslední číslice“ stálo na čtyřech místech (`Weather.cs`, `SceneConfig.cs`, `StormSceneConfig.cs`, `weather.md`) a od #1340 neplatí; komentář konstant se vložil mezi souhrn a pole `Scattered`.
- Komentář trávy v `Meadow.fx` zase stojí nad jejími parametry.
- Test mip úrovní kontroluje každý texel obou kanálů (selhal na dvou mutacích), otevřená louka měří vzdálenost od celého pole plotu.
- `CloudField.SunlightAt` nečte žádný snímek; komentář tvrdil opak.
- Dokumenty: mapu nečte dno ani voda potoka a rybníka; `finemeshes=` ji přepíná také.

## 2026-12-10 — #1340 Louka: stín u paty, pod korunami a hrana stínů mraků — desktop RDT-PC, Claude Code

První řez #1340 (majitel: „scéna mi přijde, že postrádá stíny“).

- `MeadowShadeMap`: mapa 1024² (1 j. na texel, ±512) pečená na CPU z postav výsadby. R je kolik oblohy vidí tráva (tůň u paty kmene, keře, balíku, kamene, lavičky, pás podél plotu), G stín koruny vržený sluncem kopule, i za dosahem mapy stínů slunce. Jen High a Ultra; cena +0,02 až 0,03 ms při 3840×1500 ssaa 2.
- Stíny mraků Scattered (Louka, Savana, Outback, Tropy) začínají až při pokrytí 0,3: hrana medián 46 j. místo 188, 75 % země na plném slunci, 10 % v plném stínu, průměr světla do 0,05 stejný.
- ⚠ Tůň slábnoucí od středu byla u paty keře skoro pryč (0,88): musí být celá až k okraji věci.
- ⚠ Snímky úvodního průletu ve hře nejsou párové: kamera se hýbe a start se liší o zlomky sekundy.

Otevřené: verdikt vzhledu; nižší slunce kopule jako otázka na stránce.

## 2026-12-10 — #1344 kolize následují scénu změněnou v pauze — desktop RDT-PC, Claude Code

- Hotovo: `GameplayScreen.FollowSceneChange` porovná v každém kroku scénu a řádek Scenery s tím, pro co se kolize stavěly; při změně je `SceneColliders.Remove` vyndá (tvary zpět do poolu, Bepu probudí, co na nich spalo) a postaví se obrys nové scény. Testy: odebrání + pád ležící kuličky + nová scéna ve stejném světě, a napojení v `StepPhysics` (čteno ze zdroje); tři mutace viděny selhat.
- majitel (stránka verdiktů 12-10): #1339 OK; #1344 „Vrať“ s poznámkou, že po změně scény v pauze kolize nesedí. Chyba byla v mechanismu z #1343 (obrys se četl jen při stavbě levelu), takže vrácení #1344 by ji neopravilo: opraveno a verdikt se ptá znovu.
- ⚠ Hra nemá časovou osu kláves; změnu scény v pauze ověří majitel hraním.

## 2026-12-10 — #1339 intro Louky: opravy po kontrolním čtení — desktop RDT-PC, Claude Code

Kontrolní čtení sloučeného `a8603db7` (Sonnet, jen čtení). Kód záběru se nemění, opravují se tvrzení a testy.

- **Slunce je v záběru**: kopule Louky ho má 48° vysoko, dolní hrana záběru míří asi 46° nahoru, takže kotouč stojí u paty obrazu za kmenem a po stranách vykoukne. Testy dřív stavěly slunce na 40°, mimo záběr; teď berou slunce kopule (`MeadowSun`).
- **Stromy jako ve hře**: testovací výsadba končila na 250, skutečná na 460, kde jsou kopce plné. Nové testy na 400 a 1000 rozloženích: sklon 64,6–72,7°, trhnutí 71 u/s³ (limit 150), pohled až 21,3 od objektivu.
- Předání slunce z `IntroPrologues` drží test nad zdrojem.
- ⚠ Dokument sliboval odmítnutí stanoviště pro strmý břeh, které kód neumí; opraveno. Benchmark: čísla Louky před #1339 nejsou srovnatelná.

Šest mutací, každá viděna selhat.

## 2026-12-10 — #1337 karta skla: opravy po kontrolním čtení — desktop RDT-PC, Claude Code

- Kontrolní čtení sloučení `1f699485` nenašlo chybu v jádru pravidla, čtyři drobnosti jsou opravené.
- Krok skla při vypnutém řádku Tutorial už kartu neodpálí (`Tutorial.GlassCardIsDue`): odpálená čekala ve frontě a po zapnutí řádku vyskočila nad sklem v klidu, tedy přesně to, co #1337 odstranil. Neodpálená zůstane připravená na další krok.
- Nové testy: level bez kroku skla kartu nepřipraví (na žebříčku i za ním), karta říká vlastní interval levelu (7, 10), a pravidlo výše včetně místa, kde se ho hra ptá. Šest mutací, každá shodí test.
- ⚠ Komentář v testu tvrdil, že všechny levely krokují po šesti střelách; pomocník `Play` to jen tak zakládá.
- Opravené věty: doc třídy `Tutorial`, `TryPlace`, `docs/game-feedback/tutorial.md` (za žebříčkem se sklo učí dál).

## 2026-12-10 — #1339 intro Louky: koruna stromu místo balíků — desktop RDT-PC, Claude Code

- Majitel: balíky si vlastní záběr nezaslouží, lepší je koruna stromu ze země pod strmým úhlem. Záběr balíků je pryč z obou střihů, na jeho místě a v jeho dvou vteřinách je `MeadowIntroShots.Crown`: nejvyšší strom mimo dub na pahorku a vrby, 70° vzhůru, 16°/s kolem kmene, objektiv proti slunci (listy prosvícené).
- `MeadowFigures.Bales` zrušeno (balíky zůstaly v `Solids`). Oblouk kolem lavičky už nezaobluje výšku ani neodmítá stanoviště kvůli náklonu: potřebovaly to jen balíky.
- ⚠ První rámování (62°, bod 0,8) vypadalo na papíře dobře a na snímku ukázalo kmen přes půl obrazu a nebe v rozích. Úhel a bod se ladí na snímku, ne výpočtem.
- ⚠ Dvě kontroly lavičky (`Framed`, `Clear`) neshodil žádný test; přibyly dva, oba viděné selhat.
- Otevřené: verdikt oka (jak koruna vypadá v pohybu a pod jinými oblohami).

## 2026-12-10 — #1342 tlak střely a natažení spojů: změřeno, test měří dodávanou sílu — desktop RDT-PC, Claude Code

- Změřeno (`BS3D_SHOT_PUSH_STRETCH=5`, 140 levelů): dodávaná síla (`Feel.Default`) otevře spoj o víc než 0,05 na 28 levelech, nejvíc Tightrope +0,12 (v1.0) a Volley +0,15. Není to jen předělaná Poušť.
- Tlak se nemění (sílu vybral majitel hraním, houpání chce). `ShotPushTests` má řádky v dodávané síle na nejhorších levelech a čáru `PUSH_STRETCH` 0,15; `ClusterInvariantTests` tlačí dodávanou silou, pojistka 0,35.
- ⚠ Oba testy dřív měřily původní sílu (1), ne dodávanou (2). Při čtyřnásobku se Pendant a Trophy otevřou o 0,22: strop na kuličku to neudrží (#1033).
- ⚠ Sekvence na Anchoru dává 0,10 nebo 0,21–0,23 podle běhu (vlákna).
- Nový nález: čtyři levely v1.0 visí v klidu se spojem nad 0,1 (#1346, výpis `BS3D_REST_STRETCH=1`).
- Neověřeno: jestli vteřinová mezera 0,15 kuličky čte oko jako rozbitou.

## 2026-12-10 — #1337 karta o skle až po skutečném poklesu — desktop RDT-PC, Claude Code

- Hotovo: `ceiling` se nikdy neřadí jako karta na začátku levelu (`Tutorial.WaitsForItsStep`). Není předsunutá před rozlučku, přečtená rozlučka ji neškrtne a je připravená i za žebříkem dvou kapitol (`ArmGlassPastTheLadder`).
- majitel (2026-12-08): kartu ukázat, až sklo opravdu klesne, jako vysvětlení toho, co se stalo. Nahrazuje pořadí z #605 pro tuhle kartu.
- Důkaz: běh `logshots` teď píše `[tutorial] card '…'`. Na Amphoře i na Heart (čisté profily, `fire=`) přišla karta hned za řádkem `[ceiling] Step … pressure`.
- ⚠ První level (Pennant) kartu dál nemá: žebřík mu nechává tři karty. Pokles po šesté ráně tam zůstává bez vysvětlení; napsáno v issue.
- Otevřené: jestli to nováček čte jako vysvětlení, řeknou hráči zvenku (#768).

## 2026-12-10 — #692 Cut přichází na výukovém levelu (Pagoda) — desktop RDT-PC, Claude Code

- Hotovo: Cut už nepřichází s kapitolou (`CUT_FROM_BLOCK` zrušen), ale na levelu, který má v sadě `"teaches": "cut"` (`LevelSet.CutLessonIndex`, `CampaignSet.CUT_LESSON`). Column, Crown a Lean ho tedy nemají; Prism dál od prvního levelu Věže.
- Výběr měřením: `LevelGen --cuts` má nový sloupec `half low` (slabý zásah, 10. percentil). Pagoda 111 z 724 (typický 224), Pylon jen 4, Lean 22. Test `ACutPaysWhereverItLandsOnItsLessonLevel` odmítne výukový level, kde slabý zásah uvolní méně než desetinu.
- Karta Cutu: druhý řádek „Aim low to destroy a whole storey“ místo „One cut a level“. ⚠ `TutorialCopyTests` nepustí dvojtečku ani víc než 8 slov.
- ⚠ LevelGen přepíše `Game/Levels` s CRLF; skutečná změna byla jen v `Levels.json`.
- ⚠ `LevelSet.DescribeRules` vidí hráč ve výběru levelů (řádek na klauzuli): nic navíc do něj (našla kontrola po merge).
- Otevřené: majitel si Pagodu zahraje (`C:\Users\panrd\AI\output\level-length\cut-pagoda.cmd`); pak `verdict-newcomer` (#768). #990 musí výukovému levelu nechat aspoň jeden Cut.

## 2026-12-10 — #1338 balíky sena leží na zemi — desktop RDT-PC, Claude Code

- **Hotovo:** balík na louce leží podél země pod svou délkou (`MeadowScatter.BaleWorld`): nakloněný jako zem, na svahu otočený po spádnici, na strmém (`BALE_SLOPE`) se nesází. Dřív stál vodorovně ve výšce země pod středem a 35 % balíků mělo kus délky ve vzduchu (až 0,66). Kolidér i figura pro kameru jdou z téže instance. Popis: „A bale lies along the ground“ v `docs/scenes/meadow.md`.
- ⚠ Zem pro ležící věc je ta **kreslená**: na cestě Potato jen mřížka, jejíž buňky po 15 j. stojí až 0,6 od pole. Kam se balík smí položit, se ale ptá pole samotného (`BaleCanLie`), jinak by Potato a desktop sázely jinde (našla kontrola po merge).
- ⚠ Úvod louky: střih údolí → balíky → cesta skočil ve 2 až 4 rozloženích ze 400 na skoro stejný záběr a 24 rozložení testu to neukázalo. Oblouk kolem balíků takový střih odmítá (`SamePictureNudged`), test jich hází 400.
- ⚠ Testovací výsadba (`MeadowIntroShotsTests.Plant`) hází balíky dál na jakýkoli svah: filtr by posunul keře a s nimi čísla v dokumentech.

## 2026-12-10 — #1344 fyzikální obrysy scén, etapa 2 — desktop RDT-PC, Claude Code

- Majitel (12-09): etapa 1 „funguje dobře“, pokračovat.
- **Hotovo:** minutá střela se zastaví o věže obou měst, o stan a hlediště šapitó, o skálu a dno jeskyně, o rekvizity louky a o smrky, pahýly a kameny polární záře. Co je daleko, staví se po snímcích (1 ms). Popis: „The scenery's colliders“ v `docs/game-session/physics-in-the-game.md`.
- ⚠ Pod střechou (plachta, klenba) střela zastavená rukou nemusí dostat kontakt: rozhoduje ji `DecideStruck` po kroku. `WatchForEscapes` běží po každém kroku.
- ⚠ Test, který měří kolidér proti kolidéru, mutaci nevidí (římsa věže, sukně smrku): měřit proti kreslené scéně. `collidercheck` ve scéně bez země neuměl selhat, dokud nepočítal kuličky ztracené a utopené v rekvizitě.
- Měřeno: krok Girandole +0,006 ms (město), +0,011 (neon).
- Otevřené: verdikt oka (#1344); #1345 (ostatní scény, Potato).

## 2026-12-09 — #1278 Bridge povýšen, devátý v Poušti — desktop RDT-PC, Claude Code

- Vlastník: vypadá dobře, baví, délka sedí; může se prověsit, což se mu líbí. Zůstává 9.
- **Hotovo:** `Bridge()` má geometrii a barvy prototypu (plochý most, `BridgeSteel` a `BridgeInFours` pryč). Rozpočet **24**, sklo po 7 (jeho čisté 17, 19 → 18 + 6; probe 19 + 3). Probe při 24: 19 (13–22), 0 z 16 bez koulí, 2 na čáře.
- ⚠ `Program` je partial přes všechny bloky: `BRIDGE_DECK` už měl Big Top → konstanta se jmenuje `BRIDGE_DECK_LEVEL`.
- Otevřené: Knot (boss kapitoly) jako prototyp.

## 2026-12-09 — #1278 Bridge ve čtyřech, prototyp — desktop RDT-PC, Claude Code

- Dodaný Bridge: 304 koulí, **8 barev**, 25 skupin, 15 ran (9–19), 1 z 16 na čáře, LOTTERY; plochý.
- **Hotovo:** prototyp `BridgeFours`: visutý most uzavřený do čtverce — čtyři pylony v rozích (modro-bílé pásy), mezi každými dvěma prověšené lano (červené / zlaté podle dvojice stran), ze středu lana závěs v druhé barvě k mostovce kolem čtverce (modro-bílé segmenty, ložiska v rozích). 456 koulí, 28 skupin, **4 barvy**, 19 ran (13–22) při 22, 0 z 16 bez koulí, **2 z 16 na čáře**, bez příznaků, sag 0/5. Mostovka široká 2 ztratila 4/16, o úroveň výš 7/16. Vstup Bridge 22 (dřív 48).
- Otevřené: verdikt (`bridge.cmd`), pak povýšení; pak Knot (boss).

## 2026-12-09 — #1278 Mobile povýšen, osmý v Poušti — desktop RDT-PC, Claude Code

- Vlastník: zajímavý, baví; méně napínavý než Crane (nikdy se nezhoupne pod čáru); hráč volí, jestli nejdřív střed, nebo boky; frustrace je ztráta streaku při minutí, ne čára. Zůstává 8.
- **Hotovo:** `Mobile()` má geometrii a barvy prototypu (plochý Calder, `MobileSculpture` a `MobileInFours` pryč). Rozpočet 19, sklo po 7 (probe 16 + 3 = jeho 13 + 6; čisté 11, 12, 13, 14, 19).
- Otevřené: další Pouštní level (Bridge) jako prototyp.

## 2026-12-09 — #1278 Mobile ve čtyřech, prototyp — desktop RDT-PC, Claude Code

- Dodaný Mobile: 148 koulí, **7 barev**, 19 skupin, 13 ran (6–20), LOTTERY (17 % kol „nikam“); plochý.
- **Hotovo:** prototyp `MobileFours`: kříž po úhlopříčkách leží na skle (rameno + lanko zlaté jedním směrem, červené druhým), z konců lanka k příčkám (bílé/modré) se závažím na každém konci (fialové/zlaté), ze středu šachovnicový hřídel k fialové kapce. 330 koulí, 22 skupin, **5 barev**, 16 ran (14–19) při 19, 0 z 16 bez koulí, 0 na čáře, bez příznaků, sag 0/5. ⚠ Kříž na jediném hřídeli brána odmítla (jedna barva shodí vše). Vstup Mobile 19 (dřív 46).
- Otevřené: verdikt (`mobile.cmd`), pak povýšení.

## 2026-12-09 — #1278 Crane povýšen, sedmý v Poušti — desktop RDT-PC, Claude Code

- Vlastník: nesrovnatelně lepší než původní; napínavý (cluster jde pod čáru), několikrát zachránil ve třívteřinovém okně — „dobře, level pro zkušenější hráče“. Zůstává 7.
- **Hotovo:** `Crane()` má geometrii a barvy prototypu (stará plochá verze, `CraneSteel` a `CraneInFours` pryč). Rozpočet 18, sklo po 7 (probe 15 + 3 = jeho 12 + 6; čisté 9, 9, 12, 13, 16, jednou čára).
- `ShotPushTests`: i nový Crane natáhne spoj nad 0,05 (+0,095 při silnější síle) → strand = lana Pendula, čtyřnásobek na Pennantu; tabulka všech pouštních levelů v #1342 (rozhodnout 0,05 vs 0,1 z `ClusterInvariantTests`).
- Otevřené: #1342; další Pouštní level (Mobile) jako prototyp.

## 2026-12-09 — #1343 fyzikální obrysy scén, etapa 1 — desktop RDT-PC, Claude Code

- Majitel: otázka, proč kulička proletí scénou; plán schválil.
- **Hotovo:** kulička, která opustí ostrov, dosedne na zem scény v Louce, Poušti, Horách a Polární záři (`SceneSolids` → `SceneColliders`, vnějšek ostrova, nejvýš 60 ležících přes `SceneryLitter`). Pravidla se nemění. `nocolliders`, Testbed `collidercheck`. Popis: „The scenery's colliders“ v `docs/game-session/physics-in-the-game.md`.
- Měřeno: krok Girandole 1,088 ms s collidery i bez; stavba 13 ms při vstupu z menu, vzdálená zem po výseči za snímek.
- ⚠ Bepu CCD nedrží kouli proti síti (tunel od 150 j/s) a nemá valivý odpor: obojí dělá `SceneColliders.Hold`. Paprsek přesně po hraně dvou trojúhelníků netrefí žádný: `Hold` se dívá ještě o vlas vedle.
- ⚠ Runtime nepočítá volání během startu: rozcvička staví collidery třikrát, rozloženě.
- ⚠ V těchto scénách dopadá minutá střela 130–200 j. daleko (pár pixelů) a při shozu přes okraj nepadá nic: viditelný zisk přinese až #1344.
- Otevřené: verdikt oka (#1343); #1344 (Neon City, Big Top, Cavern, rekvizity); #1345 (ostatní scény, Potato).

## 2026-12-09 — #1278 Crane ve čtyřech, prototyp — desktop RDT-PC, Claude Code

- Dodaný Crane: 152 koulí, **8 barev**, 12 skupin, 8 ran (5–12), 2 z 16 na čáře, LOTTERY, sag 1/5; plochý v jedné rovině.
- **Hotovo:** prototyp `CraneFours`: stožár z prostředku skla (modro-bílé kurzy), čtyři zlatá ramena, čtyři lana od hlavy stožáru ke koncům ramen (červeno-bílé pásy po 3), červená lanka a břemena modré/bílé. 408 koulí, 22 skupin, **4 barvy**, 15 ran (12–18) při 18, 3 z 16 bez koulí, 0 na čáře, bez příznaků, sag 0/5. Každý člen vlastní barvou = LOTTERY (11–31, 14 % kol „nikam“). Vstup Crane 18 (dřív 46).
- Otevřené: verdikt (`crane.cmd`), pak povýšení.

## 2026-12-09 — #1278 Web povýšen, šestý v Poušti — desktop RDT-PC, Claude Code

- Vlastník: tvar moderní, barvy vyvážené a k sobě se hodí; baví, nedá se useknout od stropu, odstřeluje se postupně, občas hezky zhoupne; patří kolem poloviny kapitoly (zůstává 6.).
- **Hotovo:** `Web()` má čtyři vlákna modrá/zlatá střídavě (`WEB_SPOKES` 4, `WEB_THREADS` a `WebInFours` pryč). Rozpočet **25**, sklo po 7 (jeho čisté 16, 18, 19, 21 → 18,5 + 6; probe 19 + 3). Probe při 25: 19 (17–23), 0 z 16 bez koulí, 0 na čáře.
- Otevřené: další Pouštní level (Crane) jako prototyp.

## 2026-12-09 — #1278 Web ve čtyřech, prototyp — desktop RDT-PC, Claude Code

- Dodaný Web: 338 koulí, **8 barev**, 23 skupin, 19 ran (16–22) při 46, 0 na čáře; pět vláken v pěti barvách (pětičetné na čtyřčetné mřížce).
- **Hotovo:** prototyp `WebFours`: čtyři vlákna modrá a zlatá střídavě, každé jednou barvou od okraje k pavoukovi (podpora 4-3-2-1), okraj a vazba bílo-černé, pavouk červený. 314 koulí, 23 skupin, **5 barev**, 19 ran (17–22) při 22, 1 z 16 bez koulí, 0 na čáře, bez příznaků, sag 0/5. Pásovaná vlákna (po 2/4 úrovních) dala 29/24 ran. Vstup Webu 22 (dřív 46).
- Otevřené: verdikt (`web.cmd`), pak povýšení.

## 2026-12-09 — #1278 Pendant povýšen, třetí v Poušti — desktop RDT-PC, Claude Code

- Vlastník: tvar hezký, baví; při štěstí na rozdání se dá dohrát na pár ran (useknout od skla), je kratší → patří na začátek kapitoly.
- **Hotovo:** `Pendant()` má geometrii a barvy prototypu (`PendantInHarness` a staré pomocníky V pryč), hraje se **třetí** (Rope, Minaret, Pendant, Basket, Pendulum…); jeho nahrávka Punk 03 se stěhuje s ním přes `MusicOrder.STATED["ember"]` (`MusicOrderTests` bere rodinu bez pořadí z `magma`). Rozpočet 22, sklo po 8 (probe 19 + 3; jeho čisté 6, 10, 12, 14). Probe po povýšení: 19 (13–22), 2 z 16 bez koulí, 0 na čáře.
- `ShotPushTests` měl Pendant jako „strand“: nový kámen na řetězech natáhne spoj o +0,065 (hranice 0,05) → vzorek je Crane, měření v #1342.
- Otevřené: #1342; další Pouštní level (Web) jako prototyp.

## 2026-12-08 — #1278 Pendant v postroji, prototyp — desktop RDT-PC, Claude Code

- Dodaný Pendant: 147 koulí, 7 barev, 11 skupin, 6 ran (4–15), LOTTERY + ONE-SHOT (hnědý kroužek shodí 63 %), plochý tvar V.
- **Hotovo:** prototyp `PendantHarness`: čtyři zlato-bílé řetězy od skla ke čtvercovému kroužku a čtyři závěsy z něj k rohům kamene (pyramida špičkou dolů, 7 vrstev, zdivo po 3 ve třech drahokamových barvách); přesýpací hodiny nad špičkou, ze všech stran stejné. 260 koulí, 25 skupin, 5 barev, 19 ran (13–22), 0 z 16 na čáře, 2 z 16 bez koulí, bez příznaků, sag 0/5. Vstup Pendantu 22 ran (dřív 42), sklo po 8.
- Otevřené: verdikt (`pendant.cmd`), pak povýšení.

## 2026-12-08 — #1341 načítací obrazovka na telefonu — desktop RDT-PC, Claude Code

- **majitel (2026-12-08):** konzoli na telefonu nevidí; delší načítání nevadí.
- **Hotovo:** `GraphicsDevice.Present` na Androidu nic neprohodí (MonoGame swapuje až po `Draw`) a načítání běží v `LoadContent`, takže telefon byl 1,5 s černý. `LoadingScreen.Swap` = `SwapBuffers` herního view z `MainActivity`; na Windows a Pi null. Nahrávka studeného startu: konzole od prvního snímku, 1,54 s jako dřív.
- ⚠ Cokoli kreslené na Androidu mimo herní `Draw` potřebuje vlastní swap.

## 2026-12-08 — #1278 Pendulum povýšen, čtvrtý v Poušti — desktop RDT-PC, Claude Code

- **majitel (2026-12-08):** velmi zábavný a hezký; na první pohled nijak zajímavý, ale ve hře se občas pěkně prověsí a je zábavné ho odstřelovat; není dlouhý ani těžký, ale je zajímavý. Zůstává čtvrtý.
- **Hotovo:** `Pendulum()` má klec (`PendulumRing`, `PENDULUM_CAGE_*`, páry lan střídají inkoust po úsecích), prototyp pryč. Rozpočet 24 (jeho výhry 14, 17, 18, 19 → 17,5+6; probe 19 (16–23), 1 z 16 bez koulí), sklo po 7.
- V jeho logu první skutečné okno čáry (#1334): pod čarou v 60,12 s, vysvobozen v 60,63 s (houpnutí).

## 2026-12-08 — #1336 Auto kvalita na telefonu čeká na konec boostu — desktop RDT-PC, Claude Code

- **Hotovo:** Android drží prvních 10–11 s procesu zvednuté takty; sonda tam viděla 60, zavřela se na Medium a level pak běžel na 50. `PhoneTiers.LAUNCH_BOOST_SECONDS` (13 s od `Program.Start`): sonda do té doby nesoudí.
- Ověřeno na X300 Ultra (120 Hz, studený, čerstvé profily): Belfry 52 → Low v 17,5 s (Low 79 FPS), Anchor 48 → Low (67), Knot drží Medium na 71 bez zásahu.
- ⚠ Snímek telefonu z prvních ~15 s běhu je zvednutý, ne herní. Po běhu `am force-stop`, jinak hra telefon dál hřeje (stav 2 za ~15 min).

## 2026-12-08 — #1335 Android padal při startu — desktop RDT-PC, Claude Code

- **majitel (2026-12-08):** uložená hra na telefonu se klidně může ztratit (lokální build má `versionCode=1`, instalace přes 0.6.0-dev appku přeinstalovala načisto).
- **Hotovo:** od #1218 (3. 12.) telefon padal při startu na `Parameters["HorizonHazeDistance"]` (GL uniformu zahodí). `?.SetValue` a tropický terén si fade start říká sám; telefon i PC mizí od 480.
- Ověřeno na X300 Ultra, Medium, 60 Hz: všech sedm scén v1.0 startuje a střílí. Poušť, Jeskyně, Šapitó a Neon drží 60 FPS, Hory, Polární záře a Louka (Amphora, telefon už teplý) po ~9 s klesnou na ~50; Auto se zavře dřív, v okně, které ještě drží 60.
- ⚠ CI APK sestaví, ale nespustí: pád na telefonu je vidět jen na telefonu.

## 2026-12-08 — #1278 Pendulum v kleci, prototyp — desktop RDT-PC, Claude Code

- Dodaný Pendulum: 384 koulí, 13 skupin, 10 ran (5–15), LOTTERY: dvě rány do párů lan shodí celé závaží.
- **Hotovo:** prototyp `PendulumCage`: čtyři lana svázaná bílými obručemi každou třetí úroveň od skla, páry lan střídají červenou a zlatou po úsecích; závaží spadne, až když jsou všechna čtyři lana přeseknutá v jednom úseku. 416 koulí, 29 skupin, 5 barev, 19 ran (16–23), 0 z 16 na čáře, 1 z 16 bez koulí, bez LOTTERY, sag 0/5. Vstup Pendulumu 23 ran (dřív 52), sklo po 7.
- Otevřené: verdikt (`pendulum.cmd`), pak povýšení.

## 2026-12-08 — #1334 čára: tři sekundy na záchranu, žádná střela po prohře — desktop RDT-PC, Claude Code

- **majitel (2026-12-08, Basket):** před prohrou na čáře má hráč mít pár vteřin (asi 3) na záchranu, kdy slyší řezání laseru; nikdy nesmí vystřelit, když hra skončila. Nahrazuje #710 (1,5 s) a okamžitou prohru hlubšího překročení.
- **Hotovo:** `ClusterLineWatch` bez hloubkové klauzule, okno `BELOW_LINE_GRACE` 3 s pro každé překročení; po vypršení se zamkne zbraň (`WindowSpent`) a verdikt počká na střelu ve vzduchu (max 1 s). Řezání po celé okno: smyčky bzučení na 0,25, výš s ubývajícím časem (`HoldLineCutting`). Help a karta čáry říkají tři sekundy.
- ⚠ Příčina: rána vystřelená těsně před verdiktem dopadla ve zpomaleném záběru prohry a shodila, co prohrálo. Ověřeno zkušebním levelem (těžký blok na krku): okno 3,01 s, čekání na minutí, druhá rána odmítnuta.
- Sondy LevelGenu jedou stejné pravidlo (Minaret 0 z 16 na čáře, dřív 1).

## 2026-12-08 — #1278 Basket povýšen, třetí v Poušti — desktop RDT-PC, Claude Code

- **majitel (2026-12-08):** vypadá dobře, délka sedí, baví; když střílí od začátku vysoko a nesoustředí se, často prohraje na čáře, „což je dobře“.
- **Hotovo:** `Basket()` má 4 žebra na rodinu (`BASKET_RIBS`), teplou a studenou dvojici inkoustů, `BASKET_COURSE` 6; prototyp pryč. Rozpočet 24 a sklo po 7 zůstávají: probe 21+3, jeho výhry 17 a 18 (+6). Řádek v tabulce rozpočtů.
- Jeho hlášení z hraní (střela po prohře, krátká lhůta na čáře) jde do vlastního issue.

## 2026-12-08 — #1278 Basket ve dvou rodinách, prototyp — desktop RDT-PC, Claude Code

- Dodaný Basket: 280 koulí, 16 skupin, 13 ran, **5 z 16 na čáře**, sag 1/5 po 2. ráně.
- ⚠ Kratší pásy dutou síť nezpevní: 3 žebra s pásy 1–4 kurzy prohrávala 5–10 z 16, jen se prodloužila. Pomohla až 4 žebra na rodinu (menší kosočtverce, hustší síť).
- **Hotovo:** prototyp `BasketFamilies`: 4 žebra na rodinu, rodina vinutá jedním směrem červená/žlutá, druhá zelená/tyrkysová, každé žebro mění barvu jednou (6 kurzů od spodu), okraj po sektorech. 332 koulí, 29 skupin, 21 ran (18–24), 0 z 16 na čáře, 1 z 16 bez koulí, sag 0/5. Vstup Basketu 24 ran (dřív 48), sklo po 7.
- Otevřené: verdikt (`basket.cmd`), pak povýšení.

## 2026-12-08 — #1278 Minaret povýšen, druhý v Poušti — desktop RDT-PC, Claude Code

- **majitel (2026-12-08):** vypadá dobře, baví, ale mířením vysoko a se štěstím na nabité koule jde dohrát za pár ran → patří mezi první levely kapitoly, je rychlý a jednoduchý. Zůstává druhý, po Rope (hudba se nehýbe).
- **Hotovo:** `Minaret()` barví jádro i rampu po jednom kurzu (`Band(i, …)`), prototyp a `MINARET_COURSE_*` pryč. Rozpočet 19 a sklo po 8 zůstávají: probe 16+3; jeho výhry 6, 6, 6, 9, 9 (+6 = 15), jednou prohra na čáře. Řádek v tabulce rozpočtů, lekce „rychlý level patří dopředu“.
- Dál: Basket (23), napřed změřit dodaný.

## 2026-12-08 — #1278 Poušť: zůstává pružná a krátká; Minaret v patrech, prototyp — desktop RDT-PC, Claude Code

- **majitel (2026-12-08):** pole se může v kapitole lišit level od levelu, počet koulí se držet nemusí; Poušť zůstává pružná a kratší než cíl (volba 1), zhruba 15–20 ran.
- ⚠ Dlouhý Rope prohrál na čáře 7–15 rozdání z 16 ve všech variantách: delší, podélně dělené prameny, tlustší, s jádrem, bez skla, pata na 10. Prohrává délka hry, ne výška. Rope zůstává, jak je (9 ran, 1 z 16). Pokus leží v lokální větvi `1278-rope`.
- **Hotovo:** prototyp `MinaretCourses`: jádro a rampa po jednom kurzu, 24 skupin místo 7, 16 ran (12–19), 1 z 16 na čáře, sag 0/5 (dodaný Minaret 2/5 po 1. ráně). Vstup Minaretu má 19 ran (dřív 44).
- Otevřené: verdikt (`minaret.cmd`), pak povýšení.

## 2026-12-08 — #1278 Pagoda povýšena, čtvrtá ve Věži; Věž hotová — desktop RDT-PC, Claude Code

- **Hotovo:** `PagodaColour` má patra z prototypu (5 barev, 41 skupin), kvadranty a jejich palety pryč, `PagodaTiers.json` smazán; Pagoda je 34. místo (po Leanovi), rozpočet 33 / sklo po 5 (sonda 30, 22–36; při 33 3 z 16 bez koulí; sag 0/5). Věž je překreslená celá, 10 z 10.
- **majitel (2026-12-08):** dobrý jasný tvar, barvy vyvážené, baví; míří-li vysoko a má štěstí na nabité, dohraje ji za 8 ran se 70 navíc. Takový level smí být, ale v první polovině kapitoly.
- Hudba jde s ní (`MusicOrder.STATED`, vapor).
- ⚠ Po merge prototypu jsem nepřestavěl Game, takže `pagoda.cmd` hrál z binu starý rozpočet 78. Launcher bere rozpočet z `Levels.json` v binu: před předáním vždy `dotnet build Game`.

## 2026-12-08 — #1278 Pagoda v patrech, prototyp — desktop RDT-PC, Claude Code

- **Hotovo:** prototyp `PagodaTiers` (`PagodaInTiers`, žádná sada), pagoda buňka po buňce; každý kurz je vnějšek a vnitřek, páry červená/bílá a zlatá/hnědá se střídají po kurzech. Střecha je lak venku a tělo uvnitř, patro je tělo venku a lak v srdci, špice modrá. Pět barev místo osmi, 41 skupin místo 33.
- Změřeno na vstupu Pagody: 30 ran (22–36), při 33 ranách 3 z 16 bez koulí, žádná ztráta na čáře, sag 0/5; vstup Pagody má 33 ran (dřív 78), aby ho hrál na rozpočtu.
- Otevřené: majitelův verdikt (`pagoda.cmd`), pak povýšení; Věž pak hotová (10 z 10).

## 2026-12-08 — #1278 Lean povýšen, třetí ve Věži — desktop RDT-PC, Claude Code

- **Hotovo:** `Lean()` má prstence s jádrem z prototypu (55 skupin, pata na úrovni 8, pole 32), `LeanRings.json` smazán, Lean je 33. místo (po Column a nízké Crown), rozpočet 35 / sklo po 6 zůstává (sonda 32, 26–35, 3 z 16 bez koulí; jeho dohrání 17, 22, 23, 28 a šest chce méně).
- **majitel (2026-12-08):** barvy vyvážené, baví, délka sedí; zajímavý hlavně tím, že je vysoký, takže patří k začátku kapitoly, dokud je výška nová.
- Hudba jde s ním: `MusicOrder.STATED` nebula přerovnán, ověřeno během: Crown berlin, Lean trance, Horn chillwave, Organ piano.
- ⚠ Komentář u Reveal (`Block05_Reveal.cs`) odkazoval na Leanovy kvádry; teď na `Mosaic`.
- Otevřené: Pagoda (38) jako další prototyp.

## 2026-12-08 — #1333 paleta klávesnice, druhé kolo — desktop RDT-PC, Claude Code (bs3d-97)

Majitel v chatu na 39ae9533: 4 lepší, ale trochu do zelena; 10 moc do červena; 11 do zelena/azurova; zbytek dobře (9 a 13 sedí).

Hotovo: 4 (1, .78, .64), 10 (.5, .25, .03), 11 (.46, .4, .36).

Poučení: na G513 skoro stejné kanály svítí do zelena, takže bílá je tu červená > zelená > modrá. Slabý druhý kanál ztrácí tím víc, čím tmavší klávesa (hnědá s 0,4 zelené pořád červená).

Zbývá: tři barvy znovu na jeho oko (`keytest`).

## 2026-12-08 — #1014 pulz náhledu spojení, #1007 #1327 #1328 #1329 #1330 přijaté — desktop RDT-PC, Claude Code (bs3d-87)

Verdikty ze stránky 32aj63nd4DYGLcWUMQ7bBd: #1007, #1327, #1328, #1329 a #1330 OK (zavřeno; u #1330 majitel chválí zpomalení zvuku). #1014 „Vrať“, ale funkce zůstává: koule se nemají rozsvítit hned, mají pulzovat z původní barvy do světlejší.

Hotovo (merge f79cfff2): `JoinPulse`, kosinus od 0 do původních sil (0,14 / 0,06) na polovině frekvence ducha, vrchol na jeho držení. Nově přidaná koule najíždí půl pulzu od chvíle, kdy do skupiny přibyla. `JoinPulseTests`, video v `C:\Users\panrd\AI\output\join-pulse-1014`.

⚠ Houpající se shluk přehazuje ducha mezi buňkami po desetinách sekundy; každá návštěva teď začíná z původní barvy, takže taková skupina svítí jen slabě. Zapsáno do „Not verified“ na #1014.

Otevřené: #1014 čeká na nový verdikt (`verdict-eye`).

## 2026-12-08 — #1333 paleta klávesnice podle majitelova oka, #1331 a #1332 přijaté — desktop RDT-PC, Claude Code (bs3d-97)

Verdikty ze stránky 32aj63nd4DYGLcWUMQ7bBd: #1331 OK, #1332 OK (zavřeno). #1333 „Vrať“, ale s pokynem kód i `keytest` ponechat a přeladit pět barev.

Hotovo: `BALL_LEDS` 4 (1, .84, .62), 9 (1, .36, 0), 10 (.5, .2, .02), 11 (.44, .45, .42), 13 (.45, .56, 0); osm ostatních majitel uznal.

Poučení: na jeho G513 druhý kanál svítí méně než svým podílem (oranžová s 0,2 zelené = červená, béžová s 0,4 modré = žlutá, stříbrná s 0,6 modré nad 0,45 červené = modrá). Předpoklad „zelená LED přezáří“ se nepotvrdil, z dokumentace pryč.

Zbývá: pět nových barev znovu na jeho oko (`BS3D.exe keytest`), `verdict-eye`.

## 2026-12-07 — #1007 fyzický přílet, #1010 kinds v rotaci, #1327 kamera vs. shluk — desktop RDT-PC, Claude Code (bs3d-87)

Hotovo #1007 (merge 9b38f8a1): přistálá koule se zploští do shluku, odrazí a usadí, sousedi uhnou (`BallArrival`, jen kreslení). `verdict-eye`, video v `C:\Users\panrd\AI\output\shot-arrival-1007`.

Majitel 12-07: rychlost střely zůstává 200; duch zůstává vždy; fyzický přílet ano.

#1010 zavřeno: obecné pravidlo „druh jednou zavedený zůstává v rotaci“ je v `levelgen-design-lessons.md` (merge 77e4ede8).

#1327: kamera pádu se k visícím koulím 70 levelů v1.0 nepřiblíží pod 1,2 (11 016 letů), kód beze změny.

⚠ Zploštění podél letu je z kamery hráče neviditelné (míří do hloubky obrazu). Osa musí jít do shluku.

⚠ Na levelu 3 se seedem 3 střela hned spojí a odletí; přílet ukazuje seed 5.

## 2026-12-07 — #400 průchod 23 — desktop RDT-PC, Claude Code (bs3d-97)

Hotovo: revize merge bez vlastní revize od průchodu 22 (#1327, #1328, #1329, #1331, #1332, #1333). Čisté jsou #1328, #1332 a #1333.

- #1329: komentář a dokument k přepočtu tempa načítání opraveny (60f23ed3). Na Potato začíná přepočet až čtvrtým řádkem.
- #1327: v dokumentu oprava zastaralé věty „each leg… held“. Mez zrychlení 800 platí pro skupinu 2,8 jednotky od osy. Skupina 5 až 8 jednotek od osy pod deskou 0,3 dosáhne až 1110 (8 z 1920 letů); dokument to teď říká.
- #1331: agent tvrdil, že deska rozpisu je o 2 px užší než tlačítka. Ve hře se to nepotvrdilo: hrany jsou před i po na x 710–1209.

⚠ Měření Myry v izolované konzoli neodpovídá stránce ve hře. Nález o rozvržení je potvrzený až snímkem.

Kamera pádu v rohu pole: bs3d-87 proletěl všech 70 levelů v1.0, nejblíž 1,20 od středu koule (Rocket). Kouli zasáhne jen umělý blok přes celé pole 19 pod deskou 0,3. Kód beze změny, mez je zapsaná v #1327.

## 2026-12-07 — #1333 barvy klávesnice — desktop RDT-PC, Claude Code

Hotovo #1333: klávesy už nedostávají tint koule (sRGB násobič shaderu, na LED vybledlý: modrá sytost 0,55 proti 0,83 na obrazovce), ale vlastní paletu `KeyLightModel.BallLed` (tint dekódovaný do světla a doplněný na plný jas, béžová/stříbrná/černá jako bílé a tlumená záře, hnědá/navy/olivová tmavší sousedé). Argument `keytest` dělá z klávesnice kalibrační desku: barvy po 3 s jako ve hře a na obrazovce číslo, jméno a řada třinácti. `verdict-eye`.

⚠ Na desce G513 jen první odhad: zelená LED přesvítí červenou a modrou, ladí se okem majitele, ne testem.

Otevřené: majitel řekne čísla barev, které nesedí (`keytest`).

## 2026-12-07 — #1328 čočka projektorů, #1014 náhled spojení, #990 odloženo — desktop RDT-PC, Claude Code (bs3d-87)

Hotovo #1328 (merge b7716ed3): čočka laserových projektorů je tmavé červené sklo s malým ostrým odleskem (`LaserEmitters.LENS_COLOR`). Při rozsvícené síti pořád zčervená. `verdict-eye`, snímky v `C:\Users\panrd\AI\output\laser-lens-1328`.

Hotovo #1014 (merge c4acd9a2): při míření se rozsvítí koule, ke kterým by se nabitá koule připojila (`BallsMap.CollectJoinedIfPlaced`, včetně skla). `JoinPreviewTests` ho drží shodné se skutečným dopadem. `verdict-eye`, snímky v `C:\Users\panrd\AI\output\join-preview-1014`.

Majitel: #1014 „ukázat při míření“; #990 (power-upy za 4 hvězdy) až po v1.0, `parked`.

⚠ Kanál vlnky na 0,32 (záře náhledu Cutu) vybělí zelenou skupinu do mátové; náhled spojení svítí jen 0,14.

⚠ `aim=` v Game snadno mine shluk; výchozí póza míří na střed. Kam míří duch, ukáže dočasný výpis z `LightJoinPreview`.

Otevřené: krátké spojení (0,06) nevyfoceno na osamělé kouli.

## 2026-12-07 — #1331 NEW BEST uprostřed mezi hvězdami a deskou — desktop RDT-PC, Claude Code (bs3d-97)

Hotovo: odznak stojí 31 px pod hvězdami a 33 px nad deskou (dřív 18 a 56). Sloupec výsledku nemá vlastní `Spacing`, každý řádek kromě nadpisu má nahoře `LINE_GAP`; pod hvězdami i pod odznakem `BADGE_AIR`.

⚠ Myra: skryté dítě stacku dál stojí mezeru (grid mu dá řádek), a explicitní `Height` v sobě obsahuje okraje. Obě pasti jsou v `docs/game-shell/level-picker-and-result.md`.

Otevřené: verdikt oka (snímky před/po v `C:\Users\panrd\AI\output\verdicts\1331`).

## 2026-12-07 — #1331 #1332 #1333 tři poznámky, nápověda míření na hodinách — desktop RDT-PC, Claude Code (bs3d-97)

Hotovo: z majitelových poznámek issues #1331 (NEW BEST: 18 px pod hvězdami, 56 px nad deskou), #1332 a #1333 (klávesnice dostává tinty bez dekódování sRGB). #1332: nápověda k přesnému míření je navíc na hodinách, víc než 10 s hry mimo přesné míření (`PreciseAimHint.NoteFrame`, `StepAimHintClock`), vedle tří minutí.

Majitel: hra je zábavnější z přesného míření; pohled z dálky je validní, ale připomínat každých 10 s. Nahrazuje „nikdy v sekundách“ z #1012.

⚠ Hodiny běží až od prvního výstřelu levelu: jinak měl každý skriptovaný `shot=` snímek po 10 s kartu přes horní okraj.

Otevřené: verdikt rukou (#1332).

## 2026-12-07 — #1278 Lean v prstencích, prototyp — desktop RDT-PC, Claude Code

Hotovo: prototyp `LeanRings` (v žádné sadě): šikmá věž beze změny tvaru, každá vrstva prstenec (červená, bílá, modrá, stříbrná dokola) a uvnitř jádro o dvě barvy dál; pata na úrovni 8 (pole 32 místo 34). 55 skupin ve 4 barvách místo 28; na záznamu Lean (35 střel, sklo po 6) sonda 32 (26–35), 3 z 16 bez kuliček, nic na čáře.

Poučení: jeden prstenec na vrstvu bez jádra nechá na kotevní vrstvě jednu barvu a brána ho odmítne (jedna rána vyprázdní pole).

Otevřené: majitel si prototyp zahraje (`C:\Users\panrd\AI\output\level-length\lean.cmd`).

## 2026-12-07 — #1327 kamera pádu pod sklem, #1330 revize — desktop RDT-PC, Claude Code (bs3d-87)

Hotovo #1327 (merge 7dfc2024): kamera pádu (`DropCinematic`) i prohry na čáře stojí pod spodní plochou skla (`GlassUnderside`); oblouk se snižuje přes elevaci, ne posunem. Pevné scény dostaly hladký postup oblouku a měkkou podlahu i kužel ústí: nejhorší zrychlení kleslo z ~3800 na ~500 units/s². Štítky `shipped-awaiting-verdict` + `verdict-eye`, klipy před/po v `C:\Users\panrd\AI\output\drop-under-glass-1327`.

Hotovo #1330 revize (merge ad2f1370): Retry nebo menu uprostřed zpomalení dožene doznívající motiv na 0,9 s; Continue uprostřed ho znovu nerozehraje (`ThemeWanted`); `actions=` umí `continue`; `RealTimeSourceTests` jsou přísnější (WorldClock sítě, složená přiřazení).

⚠ Level přebíjí `scene=`: `scene=aurora level=1` hraje Louku.

Otevřené: kamera pádu se nevyhýbá shluku, který při středním pádu ještě visí (širší pole nezměřena).

## 2026-12-07 — #1278 Pylon povýšen, předposlední ve Věži — desktop RDT-PC, Claude Code

Hotovo: pásy z prototypu `PylonBands` jsou teď `Pylon` (32 střel, sklo po 9, par 60 s, pole 28); prototyp smazán. Pylon se přesunul na 39. místo před Belfry, Lean (37) a Pagoda (38) o místo výš; `MusicOrder` mu nechal shoegaze, ostatním jejich nahrávku. Majitel dohrál 16, 16 a 24 a několikrát prohrál na čáře; sag 1 z 5 po 14 střelách.

Majitelův verdikt: silný, dramatický, hutný, těžký level; Cut tu dává smysl; předposlední v kapitole.

Otevřené: Lean (37).

## 2026-12-07 — #1330 zpomalená prohra na čáře — desktop RDT-PC, Claude Code (bs3d-87)

Hotovo: při prohře na čáře svět zpomalí na 0,3 (0,4 s dolů, 2,3 s drží, 0,5 s nahoru); FAILED přijde po 3,2 s místo 1,7 s. Na jednom hodinovém čase (`LineLossCinematic.Slowed`, `worldElapsed`) běží fyzika, kamera, jiskry, výbuchy, řez a síť (`WorldClock`). Řez klesne o 3/4 oktávy (pásmo 300 Hz–4 kHz drží −31,3 dB proti −31,6 dB), hudba se zpomalí o půl oktávy a dozní, znělka až s FAILED. Přeskočit jde po 1 s. `RealTimeSourceTests` pouští jen tenhle čas, `LineLossBeatTests` drží nezávislost na snímkové frekvenci.

majitel: hudba „zpomalí se a dozní“, přeskočení „po první vteřině“ (2026-12-07).

⚠ Recept na Amphoru z #1178 už neprohrává (ani před změnou); páka je `lineloss=` po výstřelu.

Otevřené: verdikt (oko + ucho), skutečná prohra v ruce.

## 2026-12-07 — #1278 Pylon v pásech, prototyp — desktop RDT-PC, Claude Code

Hotovo: prototyp `PylonBands` (v žádné sadě): příhradový stožár beze změny tvaru, ale visí níž (paty na úrovni 8 jako ostatní ve Věži, dřív 12) a v 5 barvách místo 6; nohy v pásech po dvou vrstvách (vlastní barva kvadrantu a protější), 43 skupin místo 27. Na záznamu Pylon (32 střel, sklo po 9) sonda 29 (26–31), 3 z 16 bez kuliček, 3 na čáře.

Poučení: výška Pylonu nekoupila nic, sonda prohrává 3 z 16 v obou výškách; ztráty dělá houpání příhradoviny.

Otevřené: majitel si prototyp zahraje (`C:\Users\panrd\AI\output\level-length\pylon.cmd`).

## 2026-12-07 — #1278 Organ povýšen — desktop RDT-PC, Claude Code

Hotovo: kříž z prototypu `OrganCross` je teď `Organ` (36.; 35 střel, sklo po 5, par 55 s); fasáda i prototyp smazány. Majitel ho dohrál za 22, 24, 26 a 31; sonda 32 (23–33), nikdy bez kuliček, sag 0 z 5 (čára 6,0).

Majitelův verdikt: „velmi dobrý level“, baví, líbí se, délka sedí.

Otevřené: Pylon (37).

## 2026-12-07 — #1329 načítací obrazovka jako DOS — desktop RDT-PC, Claude Code (bs3d-87)

Hotovo: místo „Loading...“ textová obrazovka 80×25 (písmo Unscii 8×16, volné dílo, `Tools/console-font.py`): logo BS3D z bloků se stínem, bubliny, řádek „... OK“ za každou hotovou část, kurzor, „Please wait...“ a pruh. Pruh běží podle času proti minulému startu (`LoadTimeline.txt`), přeškálovaný podle tempa řádků; první start měří proti tabulce z desktopu (`LoadingScreenTests` ji drží k řádkům). Start trvá 4,55 s jako dřív, 42 snímků, nejdelší čekání 0,54 s (sopka). `loadingshot=` fotí obrazovku.

⚠ Buňka 8×16 je dvakrát vyšší než široká: jednobuňkové kolečko („O“, „○“) vypadá jako nula, bublina je „()“.

Revize po merge: Potato start zapsal svou osu a další běžný start stál na 98 % půl načítání; Potato má teď vlastní soubor i tabulku.

Otevřené: verdikt majitele (vzhled), notebook neměřen.

## 2026-12-07 — #1278 Organ v kříži, prototyp — desktop RDT-PC, Claude Code

Hotovo: prototyp `OrganCross` (v žádné sadě). Organ jako ve hře je fasáda (z boku deska) v 7 barvách. Prototyp: devět píšťal 2x2 do kříže pod křížovou vzdušnicí, středová nejdelší, ramena do V; 5 barev (stříbrná těla, hnědostříbrná vzdušnice, zlatý střed, modré rameno x, purpurové rameno z). Límec je pořád jedna rána na celou píšťalu. 36 skupin; na záznamu Organ (35 střel, sklo po 5) sonda 32 (23–33), nikdy bez kuliček, nic na čáře.

Poučení: fasáda se čte jen zepředu; kříž dvou fasád drží princip a čte se ze všech stran.

Otevřené: majitel si prototyp zahraje (`C:\Users\panrd\AI\output\level-length\organ.cmd`).

## 2026-12-07 — #1278 Belfry povýšen, šéf Věže — desktop RDT-PC, Claude Code

Hotovo: pásy a prstence z prototypu `BelfryBands` jsou teď `Belfry` (35 střel, sklo po 5, par 60 s); prototyp smazán. Belfry se přesunul na konec Věže (40.), Organ, Pylon, Lean a Pagoda o místo výš. Hudba se vybírá podle místa v kapitole, proto `MusicOrder` nově řadí rodinu nebula: Belfry si nese orchestral, ostatní ve Věži mají svou dosavadní (Nebula, blok 9, se o místo posunula).

Majitelův verdikt: jeden z nejlepších levelů, ne-li nejlepší; hudba atmosférická a napínavá; na čáře prohrál 5 ze 7 a chce to; kusy nepotřebuje. Pravidlo: poslední level kapitoly je nejtěžší, „boss level“.

Otevřené: Organ (37 → 36).

## 2026-12-07 — #1278 Belfry v pásech, prototyp — desktop RDT-PC, Claude Code

Hotovo: prototyp `BelfryBands` (v žádné sadě). Belfry, jak je ve hře, prohrává sám: spodní prstenec visí 0,5 nad čárou (mřížka ho dává 6,7), sonda prohrála 9 z 16. Prototyp: bez spodního prstence, pas jen jedna vrstva, pilíře v pásech po 3 vrstvách, zvon v hnědožlutých prstencích (krk nahoře jedna skupina s lanem). 46 skupin, 5 barev; na záznamu Belfry (35 střel, sklo po 5) sonda 31 (28–35), 2 z 16 bez kuliček, 1 na čáře.

Poučení: prstenec u paty vysoké konstrukce je závaží na konci pružiny; pas o dvou vrstvách nechá uvolněný dolní pilíř houpat přes čáru.

Otevřené: majitel si prototyp zahraje (`C:\Users\panrd\AI\output\level-length\belfry.cmd`).

## 2026-12-07 — #1278 Spyglass povýšen — desktop RDT-PC, Claude Code

Hotovo: prstence z prototypu `SpyglassRings` jsou teď `Spyglass` (35 střel, sklo po 6, par 50 s); prototyp smazán. Majitel ho dohrál za 18, 20, 20 a 21; sonda 31 (26–34), 3 z 16 bez kuliček, sag 0 z 5 (čára 6,1).

Majitelův verdikt: líbí se a baví, na první pohled jednoduchý a nakonec hutný („jako seřezávat šunku z kýty“, vrstvy zůstávají viset jako sukně); kusy kolem nepotřebuje. Poprvé chtěl speciální kuličky: prisma, když nabitá barva ležela pod vrstvami a nechtěl ztratit strike.

Otevřené: další prototyp Věže, Belfry (36).

## 2026-12-07 — #1278 Spyglass v prstencích, prototyp — desktop RDT-PC, Claude Code

Hotovo: prototyp `SpyglassRings` (v žádné sadě): dalekohled beze změny tvaru, každá vrstva každého tubusu je prstenec svou barvou (námořnická/bílá, červená/žlutá, azurový okulár). 5 barev a 41 skupin místo 7 a 11. Na záznamu Spyglass (35 střel, sklo po 6): sonda 31 (26–34), 3 z 16 bez kuliček. Bez přidaných kusů (975 kuliček, nejtěžší ve Věži).

Poučení: prstenec uvnitř jiného tubusu je schovaný (12 % kol sondy bez viditelného cíle). Disky ani vysunutý dalekohled to nespravily (kratší, nebo jedna střela vyprázdní pole).

Otevřené: majitel si prototyp zahraje (`C:\Users\panrd\AI\output\level-length\spyglass.cmd`).

## 2026-12-07 — #1278 Helix bere perly — desktop RDT-PC, Claude Code

Hotovo: prototyp `HelixPearls` povýšen na Helix (level 34, `Helix.json`), pole 19, šroubovice 0,035 otáčky na vrstvu, rozpočet 48 a sklo po 5 (sonda 41, majitel 28–34). Na vlastním záznamu: sonda 41 (38–48, 3 z 16 bez kuliček), zavěšení 0 z 5, čára 4,1. Par 95 s místo 30.

Rozhodnutí majitele (2026-12-07): level se mu líbí, je zábavný, délka sedí. Jednou prohrál na čáře (po 4 střelách, sklo ještě nesjelo, pata šroubovice o 8,6 níž): „přidává hře napětí a chceme to“. Nechávám to tak.

Otevřené: Spyglass (35) jako další prototyp.

## 2026-12-07 — #1278 Helix mezi perlami, prototyp — desktop RDT-PC, Claude Code

Hotovo: prototyp `HelixPearls` (v žádné sadě): šroubovice se otáčí pomaleji (0,035 otáčky na vrstvu místo 0,05), kolem ní 12 šňůr perel (zlatá šňůra, bílá perla-osmistěn, dvě kuličky šňůry, druhá perla), každá o vrstvu delší, konce se vinou proti šroubovici. Pole 19. Na záznamu Helix (48 střel, sklo po 5): sonda 41 (38–48), 3 z 16 bez kuliček, žádná ztráta na čáře.

Poučení: šroubovice je pružina; dodaná Helix po zásahu spodního segmentu propružila pod čáru (zavěšení 1 z 5 po dvou střelách). Při 0,035 drží. Pravidlo rozpočtu: kde se rozdání rozptylují, medián + 3 vyčerpá víc než 3 z 16 (45 → 6), bere se nejmenší s nejvýš třemi (48).

Otevřené: majitel si prototyp zahraje (`C:\Users\panrd\AI\output\level-length\helix.cmd`).

## 2026-12-07 — #1278 Horn bere střapce; #1279 rozpočty schválené — desktop RDT-PC, Claude Code

Hotovo: prototyp `HornTassels` povýšen na Horn (level 33, `Horn.json`), pole 19, rozpočet 44 a sklo po 6 (pravidlo #1279: sonda 41, majitel 27–41). Na vlastním záznamu: sonda 41 (35–44, 2 z 16 bez kuliček), zavěšení 0 z 5, čára 6,6. Par 95 s místo 30. #1279 zavřené.

Rozhodnutí majitele (2026-12-07): Horn i přísnější rozpočty se mu líbí; zbývá mnohem méně kuliček, nejvyšší hodnocení a křišťálový pohár už nejsou samozřejmost, level opakuje, aby byl rychlejší nebo lepší: „napínavější a vyzývavější – tak to chceme“.

Otevřené: Helix (34) jako další prototyp.

---

## 2026-12-07 — #1278 Horn mezi střapci, prototyp — desktop RDT-PC, Claude Code

Hotovo: prototyp `HornTassels` (v žádné sadě): roh beze změny (vysoký, otevírá se nahoru), kolem něj 12 střapců do větrníku ve třech délkách: červená šňůra, bílá čepička, modrá sukýnka (kužel otevřený dolů, roh obrácený). Pole 19. Sonda 41 střel (32–44) proti 10, zavěšení 0 z 5. Záznam Horn má rozpočet 44 (pravidlo #1279), krok skla 6.

Poučení: červené sukýnky před rohem s ním splývaly (jeho červená dužina); modré stojí zvlášť.

Otevřené: majitel si prototyp zahraje (`C:\Users\panrd\AI\output\level-length\horn.cmd`).

## 2026-12-07 — #1279 přísnější rozpočty dvanácti překreslených levelů — desktop RDT-PC, Claude Code

Hotovo: rozpočet = víc z (medián sondy + 3, typické dohrání majitele + 6), sklo pětkrát za rozpočet (Column drží 5). Z 40–54 na 26–43 (tabulka v `levels-and-campaign.md`, „A level's budget“). Sonda dojde na kuličky nejvýš ve 3 rozdáních ze 16 (Bell), zavěšení 0 z 5 u všech; Fish se nejblíž dostal k čáře na 0,9.

Rozhodnutí majitele (2026-12-06): u všech testovaných levelů zbylo moc kuliček i bez míření; hra má být o něco přísnější.

Poučení: rozpočet podle nejdražšího rozdání sondy (první pokus) mu u Umbrelly a Bell nechal 20 kuliček; sonda nehledá zkratky.

Otevřené: majitel zahraje tři levely s novým rozpočtem.

## 2026-12-06 — #1278 Crown je na svém místě — desktop RDT-PC, Claude Code

Hotovo: majitel si prototyp zahrál („vypadá dobře“, průměrně zábavný, délka sedí; 16, 20 a 23 střel ze 44) a `CrownIcicles` nahradil Crown (level 32, `Six.json`): koruna s osmi rampouchy, špičky v barvě pruhu, pole 19. Sonda 26 střel (25–29), zavěšení 0 z 5.

Rozhodnutí majitele: rozpočty kuliček jsou u všech testovaných levelů moc štědré, hra má být přísnější (#1279), řeší se zvlášť.

## 2026-12-06 — #1270 hudba pro v1.0 uzavřena — desktop RDT-PC, Claude Code

majitel: `ember-punk-01` (Basket) a `ember-stoner` (Bridge) zůstávají („Obě nech“). Byla to poslední otevřená položka #1270: rodiny přiřazené scénám, jeho výběry zapečené, `summit-postrock` přegenerovaný v #1289. Issue zavřené.

---

## 2026-12-06 — #1323 #1309 #1326 verdikty OK — desktop RDT-PC, Claude Code

majitel: OK na všech třech (stránka WEATWE6BjLJphWXNsRCrTY, db `odpovedi`, 22:14; v chatu „Všude jsem odpověděl OK“). Balónkové logo, větší pohár a silnější okraj desek zůstávají; issues zavřené s odpovědí. Verdiktů mimo newcomer ve frontě: 0.

Otevřené: #1270 čeká na jeho poslech `ember-punk-01` (`level=Basket`) a `ember-stoner` (`level=Bridge`).

---

## 2026-12-06 — #400 průchod 22 — desktop RDT-PC, Claude Code

Hotovo: pět čtenářů přes merge od průchodu 21. Opraveno: `BalloonSkin` hledal nejbližší bod oblouku Newtonem z vlastního úhlu bodu a u středu misky (uvnitř evoluty) skončil na nejvzdálenějším bodě nebo v horším minimu; tlusté obrysy loga měly zub v U a D (d0538c07, test proti 4096 vzorkům, 6141 → 0). IlDiff hlásil SAME u prohozených polí structu, u změny DllImport, u InternalsVisibleTo a u `--only` bez shody (810da113). Zastaralé texty o domovech stylů míčků po #1322 (3c5ddb8d).

⚠ Nález čtenáře z výpočtu (čára nad součtem prý příliš vysoko) se v záběru nepotvrdil: čára je uprostřed. Nález o vzhledu ověř pixely, než ho opravíš.

Otevřené: verdikty #1323, #1309, #1326 na https://claude.ai/artifact/WEATWE6BjLJphWXNsRCrTY.

---

## 2026-12-06 — #1309 #1326 pohár větší, okraj desek výraznější — desktop RDT-PC, Claude Code

Hotovo: #1309 (merge b3bf4555) podle majitelova „Vrať“: pohár `SIZE` 1,6 (mezi 1,35 a 2,0), `NDC_X` −0,57, v nejbližším bodě houpání přejede ucho přes roh karty a nezakryje popisky. Užší obraz než 16:9 pohár zmenší poměrem stran (`WIDE_ASPECT`), kotva zůstává. #1326 (merge a34ab902): okraj desek 6 jednotek, kreslený na čtvrt pixelu, 80 % barvy scény.

⚠ Pohár na 4:3: posunout kotvu k okraji spolu se zmenšením ucho zase usekne; zmenšit jen velikost.

⚠ Celé pixely: okraj 3 jednotky vycházel 2 px na 1080 i na 1600 řádcích a 4,5 jednotky na 1080 přidaly čtvrt pixelu, které nikdo neuvidí. Změnu vzhledu změř v pixelech, než ji ukážeš.

Otevřené: verdikty #1323, #1309, #1326 na jedné stránce (https://claude.ai/artifact/WEATWE6BjLJphWXNsRCrTY, db `odpovedi`).

---

## 2026-12-06 — #1278 Crown mezi rampouchy, prototyp — desktop RDT-PC, Claude Code

Hotovo: prototyp `CrownIcicles` (v žádné sadě): koruna beze změny tvaru (není vysoká a je pevná), kolem ní osm rampouchů ze skla (střídavě 9 a 7 pater, bílá, azurová, bílá). Fialové špičky koruny mají barvu svého pruhu. Sonda 26 střel (24–29) proti 14, kola bez možnosti střelby 0 % proti 12 %; zavěšení 0 z 5. Pole 19.

Poučení: barva, kterou dělo podá a není kam s ní, je ztracené kolo (fialové špičky u skla). Kus v barvě figury s ní ze stanoviště splyne.

Otevřené: majitel si prototyp zahraje (`C:\Users\panrd\AI\output\level-length\crown.cmd`, pod vlastním záznamem Crown, hudba nebula-berlin).
## 2026-12-06 — #1323 logo v menu jako balónky z Blenderu — desktop RDT-PC, Claude Code

Hotovo (merge 979ab9eb): písmena loga jsou jeden balónkový potah na písmeno (`BalloonSkin`: distance field, surface nets), abeceda je jeden soubor `LetterGlyphs.json`, který čte i `build_logo.py`. Povrch `Wordmark.fx` je fit na still z Blenderu (rms ~18/255), kontura kolem slov přes stencil a fialová záře. Low, Medium i Potato kreslí stejná písmena. Cena +0,00 až +0,09 ms ze 7,1 ms na Ultra, v šumu.

⚠ `BlendState.Additive` násobí zdroj alfou: záře loga s alfou 0 se od #929 vůbec nekreslila, teď má vlastní `GLOW_BLEND`. ⚠ Kód, který běží jednou při načtení, potřebuje `AggressiveOptimization`, jinak zůstane v nultém tieru (potahy 100 ms místo 22).

Majitel na stránce výsledků: #1305–#1308, #1310, #1324 OK a zavřené, #1309 Vrať (pohár o něco větší, smí občas překrýt UI).

⚠ Stránka s verdikty ukládá do databáze artefaktu, ne jen do localStorage: odpovědi jsem přečetl až po dodatečném přidání db.

Otevřené: verdikt #1323 (eye, https://claude.ai/artifact/WEATWE6BjLJphWXNsRCrTY); #1309 přepracovat; okraj desek #1326.

---

## 2026-12-06 — #1322 styly kuliček sedmi scén v1.0 — desktop RDT-PC, Claude Code

Hotovo: majitel na stránce (https://claude.ai/artifact/N3Tid8uzHTy6VhpDQz7a46) vybral ke každé scéně styl a jednou výběr změnil. Platí poslední: Louka bublina a Hory led beze změny; Poušť vinyl (byl mramor), Polární záře mramor (vlna), Jeskyně drahokam (mramor), Cirkus vlna (vinyl), Neonové město kov (drahokam). `CampaignSet` `BALLS_*`, 50 levelů přegenerováno, jejich online žebříčky začnou znovu.

Poučení: volby čti ze stránky až těsně před zapracováním (`ArtifactData` `list`, kolekce `volby`); majitel je mezi prvním čtením a zapracováním změnil.

## 2026-12-06 — #1278 Column je na svém místě — desktop RDT-PC, Claude Code

Hotovo: majitel si prototyp zahrál („level vypadá dobře, je to zábavné i akorát dlouhé“) a `ColumnPosts` nahradil Column (level 31, soubor `Ten.json`): cihlový sloup, čtyři zkroucené sloupky ze skla, pole 13. Rozpočet 50/5 (dřív 90/5). Sonda 29 střel (27–32), zavěšení 0 z 5.

Rozhodnutí majitele: na stránce stylů vybral styl ke každé scéně (#1322), zapracuje se zvlášť.

Otevřené: prototyp Crown (32).

## 2026-12-06 — #1278 Column mezi sloupky, prototyp; začínají Hory — desktop RDT-PC, Claude Code

Hotovo: rozhodnutí majitele (2026-12-06, varianta A): vysoké levely Hor si nechávají princip výšky a dostanou kusy, které se se sklem spouštějí do záběru. Prototyp `ColumnPosts`: sloup z cihel (pruhy po třech patrech, dvě poloviny pootočené o čtvrt otáčky, čtyři barvy) a čtyři zkroucené sloupky ze skla v úhlopříčkách (bílá a modrá). Sonda 30 střel (29–33) proti 11; zavěšení 0 z 5. Pole 13 místo 11.

Poučení: kusy před úzkou figurou potřebují místo vedle ní, jinak ze stanoviště splynou s ní. V Horách není sklo (hráč ho potká až u Umbrelly).

Otevřené: majitel si prototyp zahraje (`C:\Users\panrd\AI\output\level-length\column.cmd`, pod záznamem Totem, hudba nebula-piano).

## 2026-12-06 — #1305 #1324 skleněné menu; let nad sklem chodí — desktop RDT-PC, Claude Code (bs3d-c2)

Hotovo: #1305 (699aabc7) mění desky a tlačítka menu na zaoblené sklo s tenkou hranou v barvě scény. Primární akce je světlá a dominantní a cesty na stránce výsledku stojí vedle sebe. #1324 (d560083a): výlety kamery menu se rozdávají z balíčku (`ExcursionBag`), sklo, zbraň a shluk po třetinách. Sklo je první po otevření menu a nejdéle za 138 s přijde znovu. Nad mapou, pod jejímž středem skoro nic nevisí (`GlassPass.Cover` < 0,2), letí místo skla shluk. Žádný dnešní level pod tu hranici nespadá.

Poučení ⚠: posun sestupu nad kuličky horních pater záběr zhoršil, protože osa hledí šachtou na spodní patra. Statická pole v C# se inicializují v pořadí textu, takže štětec postavený nad barvami, které jsou deklarované až pod ním, dostal průhlednou.

Otevřené: verdikty #1305–#1310 a #1324 na jedné stránce (ticho je uzavře 13. 12.).

## 2026-12-06 — #1309 #1310 pohár menší a ve světle scény — desktop RDT-PC, Claude Code (bs3d-c2)

Hotovo: #1309 zmenšil pohár na třetinu obrazu, náklon na 7° a postavil ho doprostřed volného místa vlevo od karty (5b9a6c8a). #1310 (20f714f2): pohár ukazuje scénu na hranách. Schlick je rozdělený, takže slitina má půl sytosti scény a bílé zrcadlo k obrysu ji má celou. Na obrysu svítí okraj v barvě scény místo tmavé linky z #640. V tmavých scénách se podlaha zvedá v odstínu scény. Sílu nastavuje jedno číslo `PRESENTED_SCENE_INFLUENCE`. Stránka před/po pro #1306–#1310: https://claude.ai/artifact/8XCPX19ciXCtQzJJxN3bxK.

Poučení ⚠: tónovat stíny zlata do odstínu okolí nejde. Pod modrozelenou vznikne khaki a přičtený ambient udělal z bronzu stříbro. Staged `result` bere výchozí oblohu, ne oblohu levelu, takže snímky scén je potřeba pořizovat se `sky=` z levelů (louka 1, poušť 6, hory 8, neon 16, ostatní 13).

Otevřené: #1305.

## 2026-12-06 — #1278 Anchor je na svém místě; kapitola Aurora je celá — desktop RDT-PC, Claude Code

Hotovo: majitel si prototyp zahrál několikrát („působí dobře“) a `AnchorHoops` nahradil Anchor (level 50): kříž v tahu se čtyřmi závěsy a dříkem, čtyři obruče. Rozpočet 46/9 (dřív 28/6). Sonda 26 střel (23–34), k čáře nejblíž 4,9, zavěšení 0 z 5. Kód původní kotvy (ramena v jedné rovině) je pryč. Všech deset levelů Aurory je překresleno.

Rozhodnutí majitele: ve stejné zprávě nahlásil chybu se streakem, opravenou v #1325.

Poučení: obruč na jediném spoji se po zásahu točila, ale náraz ten spoj natáhl o 0,24 průměru (test `ClusterInvariantTests`). Teď visí na pantu ze dvou spojů (0,10) a jen se kývá.

Otevřené: majitelova volba stylů kuliček (#1322, stránka), délky dalších kapitol podle #1263. Launcher `C:\Users\panrd\AI\output\level-length\anchor.cmd`.

## 2026-12-06 — #1325 minutí se rozhodne na okraji ostrova — desktop RDT-PC, Claude Code

Hotovo: majitel si všiml, že střela mimo mapu streak hned nezruší a že se „STREAK LOST“ objeví náhodně, když nestřílel. Příčina: střela, která mine všechno, se rozhodla až na kill plane (Y −42), 14 až 40 s po výstřelu; streak se pak zrušil uprostřed nové série. Teď se minutí rozhodne, jakmile střela opustí arénu (za okrajem ostrova a letí ven), v `WatchForEscapes` přes `PhysicsWorld.DecideMiss`, do 0,2 až 0,6 s. Kulička letí dál.

Poučení: pravidlo, že minutí ruší streak, zůstává (majitelovo sklo z 2026-12-02 na něm stojí). Hranici úniku má hra jen jednu, tu z #230 (`ESCAPE_RADIUS` ve `WatchForEscapes`), a ta počítá i se směrem letu: dělo může stát za okrajem ostrova.

## 2026-12-06 — #1278 Anchor mezi obručemi, prototyp — desktop RDT-PC, Claude Code

Hotovo: prototyp `AnchorHoops` (`Levels/Prototypes`, v žádné sadě), poslední level kapitoly. Kotva je kříž u skla s dříkem a čtyřmi závěsy (úvaz tlustý dvě kuličky, červený hrot), všechno jen visí. V úhlopříčkách čtyři obruče na jediném spoji, které se po zásahu otáčejí; dole sklo. Sonda 29 střel (24–47), dohráno 8 z 8, k čáře nejblíž 5,4; zavěšení 0 z 5.

Poučení: původní kotva prohrává na čáře sama (2 z 8). Konzola (rameno nesoucí hrot) v mřížce neudrží, každá druhá nosná cesta po přeseknutí nechá těžký kus houpat pod čáru. V tahu je všechno pevné. Obrázek pro `PuppetCell` začíná na lichých sloupcích, jinak se nevykreslí nic a žádná brána to neřekne.

Otevřené: majitel si prototyp zahraje (`C:\Users\panrd\AI\output\level-length\anchor.cmd`, pod záznamem Fish).
## 2026-12-06 — #1316 #1311 #1308 #1306 #1307 ProcessContact, stránka výsledku — desktop RDT-PC, Claude Code (bs3d-c2)

Hotovo: #1316 rozdělil `ProcessContact` na seznam rozhodnutí (merge fa2a6a7b). Důkazem je stopa `ContactTraceTests`, před i po bajt po bajtu stejná. Tím jsou hotové všechny potomky #1311, takže i #1311 je zavřené. Na stránce výsledku jsou tři změny, každá s `verdict-eye`:
- #1308: popisek „Total score“, linka nad součtem, pruh k další hvězdě, popisky velkým počátečním písmenem, světlejší poznámky (50942db7);
- #1306: větší hvězdy se září a čitelný prázdný slot (dbd26a2c);
- #1307: NEW BEST jako zlatý odznak (dc30e088).

Majitel (12-05): pozdější rozhodnutí nahrazuje dřívější, takže #1307 ruší duhu z #926. Duhovou paletu si nechává klávesnice (`KeyLightModel.Pastel`).

Poučení ⚠: výška stránky výsledku je rozpočet. Nová linka i pruh proto leží v řádku součtu a hvězdy jsou v řádku staré výšky. Myra kreslí pozadí jen widgetu s obsahem, takže čáru musí widget nakreslit sám přes `FlatBrush.Fill`.

Otevřené: #1305, #1309, #1310 a jedna stránka před/po pro všechny.

## 2026-12-06 — #1278 Guitar je na svém místě — desktop RDT-PC, Claude Code

Hotovo: majitel si prototyp zahrál dvakrát („level mě bavil“; jednou pomalu, jednou na čas; 18 a 21 střel) a `GuitarCradles` nahradil Guitar (level 49): 40 střel, sklo po 8 (dřív 34/7, kde jeden průchod celou sadou nechal nejdražšímu rozdání nula střel navíc). Sonda 25 střel (21–28), zavěšení 0 z 5. Devět z deseti levelů Aurory je překresleno.

Rozhodnutí majitele: přenos nárazu (#1301) „působí dobře“, zavřeno. Nové issue #1322: pro v1.0 vybere ke každé ze sedmi scén nejlepší styl kuliček na stránce, kde styl přiřadí scéně.

Otevřené: prototyp Anchor, poslední level kapitoly. Launcher `C:\Users\panrd\AI\output\level-length\guitar.cmd`.

## 2026-12-06 — #1321 #1261 erupce necuká, verdikty z 2. 12. — desktop RDT-PC, Claude Code (bs3d-cf)

Hotovo: majitel schválil celou stránku z 2.–3. 12. kromě klipu sopky (14 issues zavřeno, #1292 i s pohledem do hlavně). Trhání erupce byla skutečná chyba hry z #1260: vzorky erupce se posouvaly s časem, takže kapce v letu se každou čtvrtsekundu měnila rychlost. Teď stojí na pevných okamžicích s předstihem `EruptionPastLead` a krok se odvozuje z nejdelšího letu (merge 557566f9). Klip v článku je natočený znovu. #1261 má novou stránku 7Dj19rJiht4UuwLCyuFf5Q, mlčení platí od 13. 12.

Poučení ⚠: periodické cuknutí v klipu ukáže pohyb mezi snímky (block matching) složený podle fáze. Měření přes celý obraz ho utopí, horní část fontány ho ukázala.

Majitel: sopka i tlačítko Online Settings OK (#1261, #1304 zavřené). Otevřené: článek o sopce čeká na publish-web.cmd.

## 2026-12-06 — #1301 náraz se předává dál — desktop RDT-PC, Claude Code

Hotovo: rozhodnutí majitele (2026-12-06, doporučení A + B). Hybnost, kterou strop rychlosti (`MAX_KICK`) dřív zahodil, jde dál: po spojích od místa, kde sestřelená skupina visela, a co zbude, přes sklo do všeho, co visí do 6 polí od zásahu (0,8 na pole). Každá kulička nejvýš strop krát svou váhu; celkem nejvýš 30 kuliček na stropu.

Poučení: bez zúžení k okraji a bez horní meze natáhl čtyřnásobný náraz spoj na řetězu Pendant o 0,07 průměru (mez 0,05). Zámek sundaný celý dřív pohnul zbytkem jen tím, že do něj narazil, když odlétal.

Otevřené: majitel posoudí, jestli je to v hraní vidět a jestli to není moc.
## 2026-12-06 — #1316 #1320 builder po druzích, IlDiff v repu — desktop RDT-PC, Claude Code (bs3d-c2)

Hotovo: pravidla zvláštních druhů mají v `BallsConstraintsBuilder.<Kind>.cs` (Bomb, Zap, Acid, Frozen, Infectious, Cutter) každé vlastní soubor. Stavba, vazby a uvolňování zůstaly v hlavním souboru (merge 56b86331). `ResolveDisconnected` zůstal vcelku, i když v sobě nese procházení výbuchu. Porovnávač IL je teď nástroj `Tools/IlDiff` (merge 30799173). `--rev <revize> <projekt>` sestaví projekt v dané revizi i v pracovním stromu a porovná je. Navíc oproti verzi ze scratchpadu kontroluje parametry, atributy a obsah dat polí. Všechny přesuny z #1313–#1316 v něm vycházejí SAME.

Poučení ⚠: v Git Bash tady `grep -c $'\r'` počítá každý řádek. CR proto ověřuj počtem bajtů (Python).

Otevřené: `ProcessContact` z #1316 čeká na #1301 (bs3d-d9 se ozve). Ověří se skriptovaným během, protože extrakce metod IL změní.

## 2026-12-06 — #1313 #1314 BallRenderSet a InstancedModelRenderer po částech shaderu — desktop RDT-PC, Claude Code (bs3d-c2)

Hotovo: `BallRenderSet` má partial soubor pro styly (`.Styles.cs`) a po jednom pro každý zvláštní druh (`.Rock.cs` … `.Buckshot.cs`). Pojmenování odpovídá částem `Shaders/InstancedModel`. `BallDrawFrame` má vlastní soubor (merge 98672707). `InstancedModelRenderer` má cestu Potato v `.Potato.cs`. Vlastnosti zůstaly v jednom souboru, protože každý uniform žije na třech místech: ve vlastnosti, v `InitializeEffect` a v `SelectTechniqueAndParameters`. Rozdělení po materiálech by proto každou změnu roztrhalo do více souborů. Souhrn třídy přiřazuje skupiny vlastností k `.fxh` (merge 2cfd098c).

Poučení ⚠: v partial souborech se mění pořadí i u inicializací instančních polí, protože ty stojí v prologu konstruktoru. Před rozdělením ověř, že žádná z nich nečte jiné pole. `ildiff.cs` porovnává prolog jako multimnožinu; změněná výchozí hodnota se ukázala jako rozdíl. IL obou knihoven vyšlo SAME.

Otevřené: z #1311 zbývá #1316, který čeká na #1301.

## 2026-12-06 — #1315 hotovo: PotatoBackdrop po scénách, ArenaIsland a savana vcelku — desktop RDT-PC, Claude Code (bs3d-c2)

Hotovo: čtyři meshe z `PotatoBackdrop.cs` mají vlastní soubory a třída je partial. Každá scéna má `Potato/PotatoBackdrop.<Scene>.cs` (13 souborů) a hlavní soubor (605 řádků místo 2471) drží jen sdílené části. `ArenaMembers` má vlastní soubor. `ArenaIsland` zůstal vcelku: konstruktor staví readonly renderery všech částí najednou a tabulky podle scén jsou jeden návrh po rodinách. Savana taky vcelku (jeden konstruktor nad jedním rng).

Poučení: C# nedefinuje pořadí statických inicializací napříč partial soubory. Před rozdělením zkontroluj, že žádný `static readonly` nečte jiný. Důkaz „beze změny“: IL `Prazsky.Core` s tokeny přeloženými na jména (`ildiff.cs` ve scratchpadu). Všechny čtyři merge vyšly SAME a změněná konstanta se ukázala jako rozdíl.

Otevřené: #1313, #1314.

## 2026-12-06 — #1302 sklo se platí jako padající kulička (pravidla v3) — desktop RDT-PC, Claude Code

Hotovo: rozhodnutí majitele (2026-12-06, „pro oba souhlasím s tvým doporučením“). Sklo obarvené střelou, které odejde se skupinou, je za 20 (`GlassBallPoints` = `OrphanedBallPoints`), ne za 10. Landing nově hlásí `ColouredReleased`, počítané z buněk hned po shodě. `RulesVersion` 3. Nápověda má řádek „Glass · 20 points each“, stránka výsledku ho počítá v řádku detached.

Poučení: střela přes klíčovou dírku zámku dávala 110, střela vedle 130; teď obě 130. Skleněná kulička, která nic nedokončí, je dál promarněná střela (pravidlo z 2026-09-01 platí).

Otevřené: celkové skóre hráče se po změně verze vynuluje, dokud levely znovu nedohraje; online skóre dev buildu čekají do vydání. Dál #1301.
## 2026-12-06 — #1315 krok 1: SceneRenderer.cs drží jen renderer — desktop RDT-PC, Claude Code (bs3d-c2)

Hotovo: osm výčtů vrstev (`MarsLayer` a další) je u svých scén. `LayerDial` a struktury snímku (`SceneFrame.cs`: `SceneFrame`, `SceneLightRig`, `SceneViewpoint`, `SceneEvent`) mají vlastní soubory. Přesun je doslovný a skript to ověřil. Mars tím má tři soubory, a proto podle pravidla z #1312 dostal složku `Scenes/Mars/`.
Otevřené: `SavannaScatter`, `PotatoBackdrop` a `ArenaIsland`, každý ve vlastní větvi.

## 2026-12-06 — #1317 Mars, Meadow, Outback a Volcano rozřezané do částí — desktop RDT-PC, Claude Code (bs3d-c2)

Hotovo: každý ze čtyř efektů má složku `Shaders/<Scéna>/` s `Field.fxh` (výškové pole, které počítá i CPU zrcadlo) a `Surface.fxh` (osvětlená země). Podle scény k tomu `Moons`, `Water`, `Rivers` nebo `Bake`. V `.fx` zůstaly uniformy, vertex programy, vstupní body a techniky. Části jsou celé úseky řádků. Efekt složený z částí je znak po znaku původní soubor a `.xnb` vyšly bajt po bajtu stejné pro DX i GL. Testy čtou efekt celý přes `Repository.ShaderText`.
⚠ `#include "../Rocks.fxh"` z podsložky funguje: překladač ho hledá od složky části.
⚠ `git blame` na části potřebuje `-C`.
Otevřené: Mountain, Circus, Moon, Acacia a Space zůstaly celé. Rozřezat je, až v nich bude práce.

## 2026-12-06 — #1318 dohody mezi shadery a C# — desktop RDT-PC, Claude Code (bs3d-c2)

Hotovo: jméno pomocné funkce patří jednomu efektu (`ShaderHelperNamesTests`). Výjimkou jsou vstupní body průchodů a `TerrainHeight`/`TerrainHeightAt`/`PlainHeight`. Rozdílné funkce dostaly jméno svého efektu (`MarsCraterLayer`, `AuroraSastrugi`, `SaucerBulbs`, `ValueFbm3` a další) a `Blast.fx` bere `Hash21` z `Noise.fxh`. Všech 61 `.xnb` vyšlo pro DX bajt po bajtu stejně, změněných devět i pro GL. `ShaderConstantAgreementTests` porovnává 191 konstant shader/C# podle jména, šest pod jiným jménem a pět funkcí přepsaných člen po členu podle jejich čísel. Tabulka dohod je v `docs/rendering/noise-and-shared-headers.md`.
⚠ Čistá kompilace shaderů trvá pro DX 111 s a pro GL 581 s (Dream sám asi 100 s).
⚠ `perl 's/x/\\bY/'` i Python v heredocu zapíší místo `\b` backspace. Regex v testu pak tiše nic nenajde, proto `grep -c $'\x08'`.
Otevřené: funkce v `OffworldGround` (Mars, Měsíc) jsou záměrně bez stráže.

## 2026-12-06 — #1312 Render/ roztříděný do složek — desktop RDT-PC, Claude Code (bs3d-c2)

Hotovo: 203 souborů `Prazsky.Core/Render` je v `Frame/`, `Meshes/`, `Gameplay/`, `Setting/`, `Potato/`, `Planting/`, `Scenes/` a `Scenes/<Scéna>/` (scéna se třemi a více vlastními soubory). Kořen je prázdný a jmenné prostory se nezměnily. Tabulka „Where things are in `Render/`“ a pravidlo, kam patří nový soubor, jsou v `docs/libraries.md`. Testy čtou zdroják podle jména (`Repository.CoreSource`), takže další přesun je nerozbije. Dekompilace `Prazsky.Core.dll` před přesunem a po něm: 419 typů shodných.
Otevřené: #1313–#1318 na tom staví; #1315 rozhodne, jestli potato část scény půjde ke scéně.

## 2026-12-06 — #1304 nabídka online skóre na stránce výsledku — desktop RDT-PC, Claude Code (bs3d-c2)

Hotovo: deska s vypnutým online skóre má tlačítko **Online Settings** (otevře Nastavení na záložce ONLINE). Když tam hráč skóre zapne, Zpět pošle právě dohraný level dodatečně (`SubmitEndingLate`, jednou za stránku, s čísly uloženými při konci). Deska s textem místo žebříčků stojí vedle skóre ve stejné výšce (`SeatPlate`). Pohár se nekreslí přes stránku otevřenou nad výsledkem (`TrophyShown`) a rozostření pozadí drží. Nové testovací páky `actions=`: `onlinesettings` a `row:<řádek>`. Celý tok ověřen na skutečném dohraném levelu s `localhost:5000`; kurzor ovladače zůstává na prvním tlačítku.
⚠ Myra počítá `MinHeight` včetně okraje (`Measure`): deska umístěná horním okrajem potřebuje `MinHeight` = okraj + výška (`docs/game-session/online-boards-ui.md`).
Otevřené: verdikt oka (umístění desky).

## 2026-12-06 — #1278 Guitar mezi kolébkami, prototyp — desktop RDT-PC, Claude Code

Hotovo: prototyp `GuitarCradles` (`Levels/Prototypes`, v žádné sadě): kytara se stěnou beze změny (je zdravá: sonda 15 střel, k čáře se neblíží), kolem ní čtyři „kolébky“, skleněný osmistěn na čtyřech řetízcích ve tvaru obrácené pyramidy. Řetízky jsou dvě dvojice; po sestřelení jedné se kapka přehoupne pod druhou. Barvy jsou kytary (hnědá krku, oranžová hlavy). Sonda 25 střel (20–30) proti 15; zavěšení 0 z 5.

Poučení: řetízek vedle figury je třeba zkontrolovat patro po patru. Zadní kolébka pět polí od osy se ve druhém patře dotkla zad kytary a byla s ní jeden kus (291 kuliček místo 269).

Otevřené: majitel si prototyp zahraje (`C:\Users\panrd\AI\output\level-length\guitar.cmd`, pod vlastním záznamem Guitar). Zbývá Anchor.

## 2026-12-06 — #1278 Coronet je na svém místě — desktop RDT-PC, Claude Code

Hotovo: majitel si prototyp zahrál (tvar vypadá dobře, level baví, patří k delším a netrvá příliš; 12 a 18 střel ze 42) a `CoronetPosts` nahradil Coronet (level 48): čtyři hroty, pod každým oblouk prstence, čtyři sloupky, krystal. Rozpočet zůstal 42/8. Sonda 23 střel (20–28), zavěšení 0 z 5. Osm z deseti levelů Aurory je překresleno.

Rozhodnutí majitele: „možná až moc barev“. Oranžová, kterou jsem přidal, je pryč; co visí, nosí barvy koruny (modrá nahoře, červená dole).

Poučení: přídavek si bere barvu, kterou figura už má, tam, kde vedle té barvy nestojí. S cestou jedním výstřelem (hrot shodí oblouk) hraje majitel na polovinu střel sondy.

Otevřené: prototyp Guitar. Launcher `C:\Users\panrd\AI\output\level-length\coronet.cmd`.
## 2026-12-06 — #400 průchod 20 (úzký) — desktop RDT-PC, Claude Code (bs3d-c2)

Hotovo: přečteny merge od průchodu 19 s kódem: #1300 (bloudící kamera), #1303 (pryč vrstva bicích), #1289 (pořadí hudby Aurory). Chyba v nich není. Opraveno:
- `ShippedFilesTests.cs` měl v řetězci doslova bajt NUL, takže ho git bral jako binární a žádný jeho diff nebylo vidět. Teď je tam escape `\0`.
- `result-page-glance.md` uváděl rytmus os 9 až 16 s; s rozptylem ±15 % na konec je to 8 až 18 s.

`DocDrift`: 69 kandidátů, z nich 10 v dokumentech změněných od průchodu 19, a všechny jsou falešné. `--citations`: 429, nevyřešená žádná.

⚠ Zdrojový soubor s řídicím znakem se ani v `git diff --numstat` neukáže jako text (vypíše `-`). Najdeš je takhle: `grep -rlaP '\x00' --include=*.cs`.

Otevřené: levely #1278 jsou živá práce druhé session; Blenderové skripty loga (#1293, uzavřené) jsem nečetl.

## 2026-12-05 — #1278 Coronet mezi sloupky, prototyp — desktop RDT-PC, Claude Code

Hotovo: prototyp `CoronetPosts` (`Levels/Prototypes`, v žádné sadě), první podle pravidla „level je tvar, ne podoba“: čtyři hroty a pod každým oblouk prstence, v rozích čtyři zkroucené sloupky, uprostřed krystal se skleněným pásem. Sonda 22 střel (21–26) proti 19; zavěšení 0 z 5.

Poučení: koruna v kampani prohrává sama od sebe. Prstenec na pěti tenkých hrotech se po odstřelení jedné strany prověsí pod čáru (sonda zavěšení 1 z 5, sonda hraní 2 z 8). Oblouk pod každým hrotem to řeší. Pět kusů na čtvercové mřížce vyjde pětkrát jinak; čtyři jsou přesně stejné. Sklo na okraji tvaru musí jít celou tloušťkou, jinak zbude jedna kulička.

Otevřené: majitel si prototyp zahraje (`C:\Users\panrd\AI\output\level-length\coronet.cmd`, pod vlastním záznamem Coronet). Zbývají Guitar a Anchor.

## 2026-12-05 — #1278 Rocket je na svém místě; level je tvar, ne podoba — desktop RDT-PC, Claude Code

Hotovo: majitel si prototyp zahrál („ano, level je zábavný“; 24, 21 a 20 střel ze 40) a `RocketScales` nahradil Rocket (level 47): 40 střel, sklo po 8 (dřív 28/6). Sonda 21 střel (16–24), zavěšení 0 z 5. Sedm z deseti levelů Aurory je překresleno.

Rozhodnutí majitele (pravidlo pro všechny další levely): raketu v levelu nepoznal a nevadí to. Level nikdy nemusí vypadat jako věc z reálného světa; má být co nejabstraktnější, nejumělečtější a nejpříjemnější na pohled, něco neviděného („co to je? vypadá to hezky!“), a posuzuje se ze všech stran, protože hra je 3D. Zapsáno v `CLAUDE.md` a `docs/game-session/levels-and-campaign.md`.

Poučení: moje zavěšené kusy jsou ploché obrázky čelem ke stanovišti; z boku jsou to sloupce. Další se kreslí prostorově.

Otevřené: prototyp Coronet podle nového pravidla. Launcher `C:\Users\panrd\AI\output\level-length\rocket.cmd`.
## 2026-12-05 — #1304 #1305 #1306 #1307 #1308 #1309 #1310 obrazovka výsledků: poznámky majitele — desktop RDT-PC, Claude Code

- #1289 uzavřený: majitel nové skladby Aurory slyšel ve hře a schválil je („zní to dobře“).
- Z poznámek majitele k obrazovce CLEARED je sedm issues:
  - #1304 tlačítko z boxu s vypnutými online žebříčky rovnou k jejich zapnutí;
  - #1305 desky a tlačítka;
  - #1306 hvězdy;
  - #1307 NEW BEST;
  - #1308 celkové skóre, progress bar k další hvězdě, velikost písmen;
  - #1309 velikost a náklon poháru;
  - #1310 světlo poháru podle scény.
- Poznámky jdou proti dřívějším rozhodnutím. Issues je citují: #226 (velký „hlasitý“ pohár), #640 (tmavý obrys), #926 (duhové NEW BEST) a pravidla z `menu-look.md` (šedá škála, žádné rámečky).
- ⚠ Pohár světlo scény dostává, ale barva scény se cestou ztratí. Pozadí sedmi scén v1.0 pokrývá odstíny 21–313°, mísa jen 36–48°. Příčiny a návrh jsou na #1310.
- Otevřené: všechno jsou změny vzhledu. Fronta verdiktů je na 16, tedy nad limitem 15.

## 2026-12-05 — #1289 nová hudba Aurory: pět výběrů místo pěti nahrávek — desktop RDT-PC, Claude Code

- Majitel ze stránky vybral pět z deseti kandidátů pro Guitar. Rozhodl, že Guitar vybere agent a zbylé čtyři nahradí nejslabší nahrávky rodiny summit. Seznam schválil slovy „OK, nahraď je“.
- Hotovo:
  - Guitar (49): `postrock-c3` jako `summit-postrock`.
  - `nightdrive` nahradil hlavní `summit`, `guitarhouse` `glacier`, `liquid` `idm` a `dubtechno` `marimba`.
  - `MusicOrder.STATED["summit"]` drží každému levelu jeho místo. Dub techno má trim −2 dB, ostatní žádný.
- ⚠ Čistý master dub techna po zakódování do Ogg cvakal na švu, protože šev ležel v tichu (Ogg 8,0×, povoleno 5×). Pomohlo otočit smyčku o 16 taktů (`music-bake.md`).
- Měření a slova majitele k nahrazeným nahrávkám jsou na #1289. Mastery a `apply_picks.py` jsou v `masters-1289`.

## 2026-12-05 — #1303 pryč s vrstvou bicích: hudba hraje vždy celá — desktop RDT-PC, Claude Code

- Majitel (5. 12.) u stránky #1289 zjistil, co znamená přepínač „V klidu / U čáry“: „To naprosto vysvětluje, proč mi tolik skladeb přišlo ‚low-res‘ a ‚bez basů‘. Jednoznačně toto chci odstranit, vždycky má hrát ‚u čáry‘.“
- Hotovo: pryč je `DrumLayer`, `Intensity` a `Game/Music/Drums` (119 souborů, 151 MB), stejně tak v Pi, Androidu a MusicBake. `separate-drums.py` a `drum-share.py --pairs` zůstaly jen jako měření.
- ⚠ #495 dostal OK na třech offline renderech jedné kapitoly a rozšířil se na všechny. Ve hře přitom většinu levelu hrál ztišený mix. Míchání, které se mění podle hry, se posuzuje ve hře, ne na ukázkách.
- Stránka #1289 je bez přepínače, hraje skladby celé.

## 2026-12-04 — #1293 logo v Blenderu: 4K při 60 obrazech a barvy filmu — desktop RDT-PC, Claude Code (bs3d-1b)

- Hotovo, sloučeno. Majitel: „Odlesky vypadajá dobře! Teď vyrenderuj 4K 60FPS verzi, která se bude hodit pro trailer.“
- `--fps 60`: časová osa zůstává ve snímcích po 1/30 s, obrazy mezi nimi se renderují mezi klíči. Celý snímek při 60 je snímek při 30 (rozdíl nejvýš 1 z 255), mezisnímek leží v půli cesty. 388 obrazů 3840×2160 trvalo 6,1 h.
- ⚠ Film, který stříhá Blender 4.2, má matici BT.601 a žádné značky; přehrávač ho čte jako BT.709 a barvy posune (zelená písmena G 204 → 185, zeď 4 → 12). Takové byly všechny dosavadní náhledy mp4; PNG jsou správně. Film k uchování stříhá `Tools/web-capture-encode.py --pattern "logo-*.png" --master`.
- Majitel (5. 12.): master „vypadá dobře“, „to mi zatím stačí“, trailer se bude řešit, až bude vycházet verze 1.0. #1293 zavřeno; co pro trailer existuje a co by střih potřeboval, je na #1271.

## 2026-12-03 — #1278 Rocket nad vahami, prototyp — desktop RDT-PC, Claude Code

Hotovo: prototyp `RocketScales` (`Levels/Prototypes`, v žádné sadě): raketa beze změny, kolem ní pět vah (rameno zavěšené uprostřed, pod konci závaží, jedno skleněné). Sestřel závaží rameno překlopí; střela do závěsu nebo ramene sundá váhu celou. Sonda 22 střel (17–27) proti 11; při 40 střelách zavěšení 0 z 5.

Poučení: obrázek na vlákně z jednotlivých spojů se volně otáčí kolem svislé osy (první návrh stál ze stanoviště hranou). Pomáhá pant: poslední kulička závěsu má dvojče ve vedlejší řadě a rameno visí pod oběma. Kus před figurou, která vyplní šířku pole, ji ze stanoviště zakryje. Zrcadlený obrázek se kreslí kolem prostředního sloupce.

Otevřené: majitel si prototyp zahraje (`C:\Users\panrd\AI\output\level-length\rocket.cmd`, pod záznamem Key). Zbývají Coronet, Guitar, Anchor.
## 2026-12-03 — #1300 Konec levelu: kamera jako znuděný kameraman — desktop RDT-PC, Claude Code (bs3d-08)

- Hotovo, čeká na verdikt (`verdict-eye`). Majitel: pod rozmazáním má být pohyb plynulý, pomalý a „velmi náhodný, nic není v tenhle moment deterministické, jako kameraman, co se nudí“.
- Pohled na ohňostroj je jen jednou, dokud je obraz ostrý. Pak přebírá `WanderingLens`: sedm os, každá je B-spline přes náhodné body v jiném rytmu.
- ⚠ Řada navazujících smoothstepů na konci každého stojí, a to působí jako stroj. B-spline nestojí nikdy a je hladký i ve zrychlení.
- ⚠ Starý pohled po poslední raketě spadl o 35° v jednom snímku a u kanónu se díval 64° vzhůru: zdvih cíle ve světových jednotkách není úhel.
- ⚠ `result` otáčí oblet dvakrát (menu běží pod stránkou). Skutečný konec ve skriptu: level s jednou bombou, `detonate=`, `skiptakeover=`, `loglens`.

## 2026-12-03 — #1278 Key je na svém místě — desktop RDT-PC, Claude Code

Hotovo: majitel si prototyp zahrál („level je příjemný“, 24 a 25 střel ze 40) a `KeyLocks` nahradil Key (level 46): 40 střel, sklo po 8 (dřív 32/7). Sonda 28 střel (26–31), zavěšení 0 z 5. Šest z deseti levelů Aurory je překresleno.

Poučení: majitel si všiml, že po sestřelu se zbytek mapy „ani nepohne“. Změřeno: zámek visící jen na skle po sobě nenechá nic, kam by `ShotPush` dosáhl (38 % sestřelů v tomto levelu, zbytek se pohne o 0,12 kuličky proti 0,27). A sklo obarvené střelou se počítá jako shoda (10 bodů), ne jako pád (20): zásah přes sklo dnes platí méně.

Otevřené: obojí čeká na jeho slovo (viz issue). Další prototyp: Rocket. Launcher `C:\Users\panrd\AI\output\level-length\key.cmd`.

## 2026-12-03 — #1293 logo v Blenderu: kerning O–T a odlesky pod nízkou kamerou — desktop RDT-PC, Claude Code

- Hotovo, sloučeno: záporný kerning dvojice O–T (`KERNING`, −0,137), řádek se centruje sám; `check_kerning.py` měří vzdálenost dvou písmen na sítích přes obě vlny a průnik ohlásí chybou. Světelné pásy visí na `Band rig`, který se otáčí zrcadlově proti kameře.
- majitel (3. 12.): druhý průchod „vypadá skvěle“; řádek se „čte trochu jako SHOO TER“; kerning „je dobrý“; „opravu odlesků chci“.
- ⚠ Písmena byla sázená na stejnou vzdálenost krajních bodů. Kulaté O a rameno T se v jedné výšce nepotkají: nejbližší body 0,159 od sebe proti 0,040 u ostatních dvojic.
- ⚠ Čelo písmene je zrcadlo: jde-li kamera dolů, to, co čelo ukazuje, jde nahoru. Pásy otočené S kamerou bledost ztrojnásobily (12,4 % → 39,4 %), teprve PROTI ní zůstal odlesk pruhem.
- Zbývá: verdikt okem na odlesky. Film 1920×1080 je vyrenderovaný (53 min), jeho cena je v README.

## 2026-12-03 — #400 průchod 19 (úzký): telefonní menu, kampaň, scény — desktop RDT-PC, Claude Code (bs3d-08)

- Hotovo, sloučeno. Pět čtoucích agentů nad 21 sloučeními od průchodu 18, každý nález ověřen v kódu nebo v běhu. Seznam čistých je v komentáři #400.
- Opraveno (#1152): na telefonu zůstal pod jménem právě vybraného levelu žebříček předchozího, dokud jeho požadavek nedoběhl.
- Opraveno (#1280): `checkargs` prohlásil za přesný i řádek, který natáčení odmítne.
- `DocDrift --citations` čte i tučné začátky odrážek, odkazy na sousední dokument a citace přes konec řádku: 429, všechny sedí. `WindingCheck` na mainu nic nehlásí.
- ⚠ `Effect.Parameters["jméno"]` není v MonoGame 3.8.5 průchod seznamem, ale hash: 25 ns, technika 75 ns. Pravidlo v `BestPractices.md` §1 platí dál, důvod je opravený. Staré výskyty ve vykreslování se nevyplatí přepisovat.
- Otevřené: zbytek sloučení od průchodu 18 nečten.

## 2026-12-03 — #1227 Outback: hory se neopakují — desktop RDT-PC, Claude Code (bs3d-08)

- Hotovo, sloučeno: šest druhů hor místo dvou (hřbet, skupina kopulí, stolová hora, pruhovaný kopec, velrybí hřbet, sloup), rozdělené tak, aby vedle sebe nikdy nestály dvě stejné. Suť a spadané balvany pod stěnami. Podobnost hor v jednom záběru hlídá `OutbackFormationVarietyTests`.
- ⚠ Poučení: tvar skály se nesmí počítat v pixelu. Herní snímek narostl z 6,7 na 10,5 ms, upečený atlas (`OutbackShapeBake`) ho stáhl na 6,4.
- ⚠ Poučení: po změně terénu přelož i `GameAndroid`. OpenGL ES má 32 registrů na program, DirectX nic nehlásil.
- Cestou opraveno: na Nízké stály vzdálené hory na pruhu nebe, na Nízké a Střední byly v pláni bílé čárky.
- Zbývá: verdikt. Na telefonu ani notebooku neměřeno, žádný vydaný level tu není.

## 2026-12-03 — #1293 logo v Blenderu: druhý průchod — desktop RDT-PC, Claude Code

- Hotovo, sloučeno: obrázek bez „zubů“ ve spojích, jeden povrch pro písmena i terč, animace 6,5 s místo 12,2 s (jeden pohyb kamery, dvě vlny, pop na 3D, puls záře, bubliny za logem, žádné stíny na zdi).
- majitel (3. 12.): zub v jednom rohu ze dvou; písmena jako fólie s fleky; „jako by ležela na desce“; 6–7 s; logo dosedne na velikost napoprvé. Obě poznámky doslova na issue.
- ⚠ Zub nebyl v geometrii: tenký odlesk přecházel příliš úzké údolí spoje. Rohy se soudí v odlescích, ne v obrysu.
- ⚠ Fóliový vzhled dělal hlavní světelný pás, který se z nízké kamery zrcadlí v celé ploše písmen. Než obviníš lampu, vyrenderuj snímek bez každé zvlášť: dvě moje domněnky byly špatně.
- Zbývá: verdikt okem; render 1920×1080 a jeho cena. Vše v `Tools/logo-blender/README.md`.

## 2026-12-03 — #1218 Tropická scéna: kopce za lagunou — desktop RDT-PC, Claude Code (bs3d-08)

- Hotovo, sloučeno: protější břeh má dvě pásma kopců s hřbety a roklemi (gradientní šum, `TerrainMirror` ho počítá bit po bitu stejně), vzduch podle vzdálenosti místo dvou světlých oparů a džungli: na všech stupních malované koruny, na High a Ultra navíc asi 7000 stromů a 300 palem (`TropicalFarStand`). Rozložení vzdálených stromů po výsečích je teď společné s lesem (`StandInstances`), les vyšel bod po bodu stejný.
- Poučení: koruny malované podle derivací obrazovky se bez supersamplingu rozpadly na dvoupixelové čtverce, sklon se musí spočítat. Kulaté koruny na mřížce vypadají jako dlažba, okraj musí být roztřepený. Stromy se kreslí před zemí pod sebou, její drahé pixely se pod nimi zahodí.
- Cena: herní pohled na High 5,90 → 6,36 ms, pohled shora levnější; Medium +1,2, Low +0,5.
- Zbývá: verdikt. Notebook ani telefon neměřené, žádný vydaný level na pláži není.

## 2026-12-03 — #1267 vlny narážejí do ostrova — desktop RDT-PC, Claude Code (bs3d-08)

- Hotovo: voda vystřikuje nad okraj tam, kde kreslená vlna opravdu narazí do zdi (`BreakerStrikes`, `SeaBreakers`, `Breakers.fx`), kolem ostrova leží pěna a hřebeny šplhají po kameni. Testy `SeaBreakerTests`, dvacet vložených chyb je shodilo.
- Moře běželo proti vlastnímu větru. Znaménko fáze je teď `- w*t` i v laguně.
- ⚠ Poučení: voda nezapisuje hloubku, takže kámen kreslený po ní překreslil každý hřeben před sebou. To byla ta stížnost „prochází a nenaráží“. V moři se proto barva ostrova kreslí před vodou (`Backdrop.LapsIsland`), ve všech třech programech.
- Pod patou ostrova svítil v údolích vln obzor. Kreslí se tam skála.
- Cena na desktopu: při hře 0,07 ms, zblízka u návětrné strany 1,1 ms.
- Zbývá: verdikt okem. Příboj nemá zvuk a žádný dodávaný level na moři není.

## 2026-12-03 — #1224 Každá pata v lese sedí v zemi — desktop RDT-PC, Claude Code (bs3d-08)

- Na High a Ultra má každý strom, pařez, kámen, kláda i sloup kupku jehličí (`ForestSeats`, kreslí ji sama podlaha) a kmeny mají náběhy a kořeny (`RootFoot`). Kmeny smrků, pařezy, klády a kameny kreslí materiál rostlin. Low, Medium a ostatní scény jsou beze změny.
- Cena na desktopu: 9,47 → 9,84 ms přes sedm výsadeb při `ssaa=2`.
- ⚠ Kdo v lese něco staví na zem, bere výšku **nakreslené** země (`ForestBackdrop.DrawnFloor`). Od výškového pole se liší až o 0,37.
- ⚠ Kupka musí být obyčejná podlaha dřív, než zajde pod zem. Jinak je z ní tmavý kotouč s hranou.
- ⚠ Celý kmen smrku uvnitř koruny stál 0,18 ms, i když není vidět.
- Návod je v `docs/scenes/forest.md`, „How a foot stands in the floor“.
- Otevřené: majitelův verdikt na vzhled (`verdict-eye`).

## 2026-12-03 — #1221 Podrost lesa místo hračkovitých listnáčů — desktop RDT-PC, Claude Code (bs3d-08)

- Malé listnáče byly dospělé stromy zmenšené na pětinu. Na High a Ultra je nahradil podrost (`ForestUnderstorey`): 60 mladých stromů (buk, bříza, javor; vlastní mesh `ForestYoungTreeMesh`) a 90 lísek.
- Dospělé listnáče mají na všech úrovních kvality vlastní rozsah velikostí. Pod polovinou výšky okolních smrků jich stojí 4-5 %, dřív 17-19 %.
- Cena na desktopu je v průměru sedmi výsadeb +0,45 ms (9,35 → 9,80 ms při `ssaa=2`). #1299 předtím ušetřil víc.
- **Poučení 1:** smrk zmenšit lze, listnáč ne. Rozvětvený kmen a koruna ze shluků vypadají v malém jako hračka.
- **Poučení 2:** bříza bez tmavých jizev je plastová tyč.
- **Poučení 3:** když listy mladého stromu nevrhají stín na vlastní korunu, je z něj jedna zelená plocha.
- Otevřené: verdikt majitele (`verdict-eye`). Neměřeno na referenčním APU. `WindingCheck` hlásí na mainu dva keře savany jako obrácené, nesouvisí s tím.

## 2026-12-03 — #1299 Hloubka listů předem — desktop RDT-PC, Claude Code (bs3d-08)

- Listové karty mají vlastní program (`AcaciaLeaves`) a na High a Ultra se nejdřív zapíše jejich hloubka, teprve pak se stínují (rovný test hloubky). `PlantPrograms` je společný pro `PlantPass` i savanu. Obraz je stejný do pixelu.
- Úspora na desktopu při `ssaa=2`: les 0,7-1,6 ms, savana 0,7, louka 0,3-0,4. Úvodní obrazovka hry nad lesem na Ultra 12,28 → 11,14 ms.
- **Poučení 1:** `clip()` za nevybranou větví pořád ruší časný test hloubky. Kmeny, keře a kameny se kvůli listům stínovaly i za vším, co je zakrývá.
- **Poučení 2:** stínování na položené hloubce musí řezat znovu. Bez řezu vyhrála odříznutá část karty pixel tam, kde protíná jinou kartu přesně v její hloubce (0,3 % pixelů lesa).
- **Poučení 3:** výsadba hýbe snímkem o půl milisekundy, proto měřit vždy více `sceneseed`.
- Neměřeno na referenčním APU ani na telefonu (tam je jen rozdělení programů). Popis: `docs/rendering/plant-programs.md`.

## 2026-12-03 — #1286 průlet lesem ukazuje lampy a větrník — desktop RDT-PC, Claude Code (bs3d-08)

Hotovo: průlet má čtyři záběry ve stejných deseti sekundách. Les shora, háj ve světle lamp, jeřáb podél lampy, až se vedle stínítka objeví větrník, a jeřáb z korun k větrníku. Dřív šel druhý záběr k nejhustšímu háji celého lesa a ten stál většinou ve tmě na kopcích; třetí končil téměř černým obrazem.

⚠ Průlet znal jen 240 stromů, které kreslí každá kvalita. Na Vysoké a Ultra jich je o 560 víc, takže jim kamera nemusela uhnout. Platí pro každou scénu, kde vyšší kvalita něco přisazuje: cestu měř proti nejplnější výsadbě.

⚠ Film z `levelfile=` začíná pod počasím louky a osm sekund se prolíná do nového. To je záměr (#411), ne chyba scény.

Otevřené: verdikt majitele (`verdict-eye`).

## 2026-12-03 — #1284 světlušky v lese: menší a víc — desktop RDT-PC, Claude Code (bs3d-08)

Hotovo: místo dvanácti půlmetrových světel je kolem ostrova 400 drobných žlutozelených teček, od země do čtyř metrů a hluboko mezi kmeny. Při hře je jich vidět kolem deseti. Barva, velikost i počet jsou podle předloh tří modelů; čísla jsou v `docs/scenes/forest.md`. Kde světluška je a jak svítí, říká `ForestFireflySwarm` bez grafického zařízení, takže to drží testy.

⚠ Vzdálené světlo se nesmí zmenšit pod kus výšky obrazu, jinak zapadne mezi vzorky a problikává. Ztlumené je o poměr šířek, ne ploch: podle ploch se daleké světlušky ztratily.

⚠ Čas procesoru v kreslení měř v malém rozlišení. Když grafika nestíhá, čekání na ni spadne do libovolného volání a 60 µs vypadá jako 6 ms.

Otevřené: verdikt majitele (`verdict-eye`).

## 2026-12-03 — #1285 barvy lesa jako celek, #1261 článek o sopce — desktop RDT-PC, Claude Code (bs3d-08)

**#1285** (3e54ffab): vina byla ve světle, ne v materiálech. Spodní pětina kupole je `HorizonColor` světelného rigu a pod kupolí 15 to byla tyrkysová: bílý větrník byl modrý, kámen olivový, listí křiklavé. Teď je teple šedá stejné síly a s ní jsou přebarvené kámen, jehličí, kůra, mech a zem. Měřeno po oblastech v OKLab proti předlohám tří modelů; tabulka je v `docs/scenes/forest.md`. Obloha zůstala tmavá schválně (#961). Čeká na verdikt (`verdict-eye`), tichem do 10. 12.

**Ponaučení:** než začneš přebarvovat materiály scény, podívej se na spodní pětinu její kupole. Část albed bývá namíchaná proti ní.

**#1261** (6a37c55e): článek `lava-that-remembers-how-hard-it-was-thrown` s jednou dvojicí záběrů. Na webu není, publikuje majitel. Čeká na verdikt (`verdict-eye`), tichem do 10. 12.

## 2026-12-03 — #1222 #1223 les: vzdálené stromy a kmeny smrků — desktop RDT-PC, Claude Code (bs3d-08)

Hotovo: kopce za lesem mají místo kuželů a kopulí zhrublé stromy z vysazeného lesa, v poměrech jeho variant. Smrk je společný s Aurorou, listnáč je nový (`StandBroadleafMesh`), kmeny mají barvu kůry. Porost je levnější než dřív: 0,16 ms místo 0,28. Ultra kreslí jemnější stromy až na okraj.

Zelený kmen z #1222 měly hlavně blízké smrky. Sloup uvnitř koruny měl barvu jehličí; teď je to kůra ve tmě.

⚠ Kůra uvnitř koruny nesmí být světlejší než asi třetina kmene. Jinak slunné kopce zrezaví a les vypadá uschlý.

Výměna vzdáleného stromu za vysazený podle vzdálenosti od kamery (jako v Auroře) tu není: vysazený les v téhle scéně nebere opar a vyměněný strom by stál černý mezi zamlženými.

Otevřené: verdikt majitele (`verdict-eye`).

## 2026-12-03 — #1226 rostliny v Outbacku ve stínu skal — desktop RDT-PC, Claude Code (bs3d-08)

Hotovo: keře, trsy, stromy, klády i kamínky čtou zapečený stín skal, který předtím četla jen země. Společný kód je v `TerrainShadow.fxh`; `PlantPass.SetTerrainShadow` ho nastaví jen kolem svého kreslení, protože efekt rostlin sdílejí všechny scény.

Zapečený je stín na zemi. Bod nad zemí se proto ptá na místo, kam dopadá jeho vlastní paprsek, a strom na hraně stínu je zastíněný jen do výšky, kudy stín prochází.

Cena: 0,04 ms mezi trsy v Outbacku, 0,01 až 0,03 ms v Savaně a na Louce.

Nehotovo záměrně: ostrov, dělo a shluk tento stín nečtou (pod kupolí 21 k nim žádný nedosáhne).

## 2026-12-03 — #1225 trsy trávy v Outbacku leží na zemi — desktop RDT-PC, Claude Code (bs3d-08)

Hotovo: trsy spinifexu a padlé klády stojí na zemi pod svým středem a kopírují její sklon (`OutbackPlanting.LaidOnTheGround`). Předtím začínala pod zemí každá jehla, 18 % jich mělo v zemi třetinu délky a 42 ze 110 klád mělo celý konec zasypaný. Teď nic z toho. Klády dostaly povrch kamenů (dírky, praskliny, rudý prach), protože odkryté a hladké působily jako trubka.

⚠ Osazení „na nejnižší bod pod půdorysem a ještě kousek níž“ je pro věci, které ze země vyrůstají. Na to, co na zemi leží, nestačí rezerva pár setin.

Cena beze změny (7,83 ms mezi trsy před i po). Keře, stromy a kamínky mají osazení původní.

## 2026-12-03 — #1298 CI si nechává přeložené shadery — desktop RDT-PC, Claude Code (bs3d-08)

Hotovo: běh, který nesáhl na shader, trvá 8 minut místo 12 až 18. Android 260 s místo 730 až 980, `build` 484 s. Klíč je hash všeho, co do shaderů vstupuje, bez záložních klíčů: buď jsou přesně tyhle, nebo se přeloží všechno. Release překládá vždy od nuly.

Cache balíčků NuGet zůstala jen úloze `build` a začala od prázdna (0,5 GB místo 1,9). Androidu nešetřila nic a ARM dvanáct vteřin.

⚠ `restore-keys` dělá z cache sněhovou kouli: každý nový klíč zdědí všechno z předchozího. Prefix `nuget-Windows-` navíc pasoval i na cache Androidu.

⚠ mgcb pozná hotový efekt podle času zápisu zdroje a checkout dá všem souborům čas „teď“. Zdroje proto dostávají jeden pevný čas (`docs/build-and-release.md`).

## 2026-12-03 — #1266 plameny a kanón v savaně — desktop RDT-PC, Claude Code (bs3d-08)

Hotovo: oheň, který stojí mezi kamerou a ostrovem, se kreslí až po dělu a shluku. Dřív ho obojí přemalovalo, protože plameny nezapisují hloubku a kreslily se s krajinou. Při hraní to vidět nebylo (kamera stojí uvnitř kruhu ohňů), v letu domů a v menu ano. Ohně se navíc kreslí od nejvzdálenějšího, každý se svými jiskrami.

Pravidlo: `GroundedPart` a `SavannaBackdrop.StandsBeforeArena`, popis v `docs/scenes/shared-effects.md`.

⚠ Dvojice snímků letu před a po potřebuje `sceneseed=` i `seed=`; se samotným `seed=` se savana i let pokaždé vysází jinak.

## 2026-12-03 — #1251 přehled všech testů — desktop RDT-PC, Claude Code (bs3d-08)

Hotovo: tabulka skupin s verdikty a čísly je v issue. Testy v CI běží 2 minuty místo 8, na desktopu 75 s místo 183 s. Smazané jsou čtyři testy, které jen opisovaly vzorec shaderu, a v šesti dalších třídách takové řádky.

Do kódu jsem zkusmo dal 36 drobných chyb. Testy jich 17 zachytily, 8 ukázalo skutečnou mezeru (dnes má každá test), zbytek nic nemění nebo je to vzhled. Pravidla kampaně (odemykání, přeskakování) proto leží v knihovně jako `CampaignRules`, kde na ně testy dosáhnou.

⚠ Červené CI za poslední tři měsíce skoro nikdy nebyla chyba hry, ale nestálý test: závislost na pořadí vláken, na GC nebo na volném vláknu poolu.

⚠ Test, který čte zdroják, drží číslo na dvou místech nebo zákaz v celém repu. Vzorec shaderu řádek po řádku ne: spadne při každém přepsání a špatný obraz pustí.

## 2026-12-03 — #1265 skleněný strop skrz trychtýř — desktop RDT-PC, Claude Code (bs3d-08)

Hotovo: deska stropu je zespodu vidět i skrz sklo trychtýře. Nebylo to jen Snem, ale každou scénou s ostrovem zespodu otevřeným, a ne při hraní (tam je pořadí správně od #1013), ale v letu scény přehraném nad menu, v Testbedu a v editoru map.

Příčina: sklo trychtýře zapisuje hloubku a deska se kreslila až po něm, takže za trychtýřem neprošla testem. Kdy má jít první, teď říká jedna funkce pro všechny, `CeilingPlate.SeenFromUnder`; popis je v `docs/rendering/glass.md`.

## 2026-12-02 — #1289 lupnutí na švu bicí vrstvy — desktop RDT-PC, Claude Code (bs3d-08)

Hotovo: při hledání „glitchů“ v `summit-postrock` se ukázalo, že nahrávka sama nepraská, ale pět jiných ano. Jejich bicí vrstva měla na švu smyčky skok 0,8 až 2,8 % plného rozsahu a v klidné hře lupla jednou za kolo: `summit` (level 41), `bigtop-tightrope`, `lunar-drone`, `mural-sunset`, `skyline-lounge`. Oddělené znovu. `separate-drums.py` je nově v repu a `MusicBake --shipped` takovou smyčku odmítne, i v CI.

⚠ Stránka s plnými nahrávkami tohle ukázat nemohla: lupnutí je jen v klidném mixu (`full - 0.8 × bicí`), který hráč slyší většinu času. Příští výběr hudby ho má pouštět taky.

Zbývá: majitelův výběr náhrady za `summit-postrock`, mastery v `masters-1289`.

## 2026-12-02 — #1278 Key mezi zámky, prototyp — desktop RDT-PC, Claude Code

Hotovo: prototyp `KeyLocks` (`Levels/Prototypes`, v žádné sadě): klíč s deskou beze změny, kolem něj osm plochých zámků (třmen u skla, oranžové tělo, klíčová dírka ze dvou skleněných kuliček). Střela do třmenu sundá celý zámek. Level tím dostal sklo. Sonda 27 střel (26–32) proti 12; při 40 střelách zavěšení 0 z 5.

Poučení: dvě výšky dělají dvě řady viditelné (krátký třmen vně, dlouhý uvnitř). Vlastní rozpočet Key (32) je pro sondu bez rezervy, hraje se pod záznamem Teapot (40).

Otevřené: majitel si prototyp zahraje (`C:\Users\panrd\AI\output\level-length\key.cmd`, hraje `summit-glacier`, ne hudbu Key). Zbývají čtyři levely kapitoly.

## 2026-12-02 — #1297 nestálý test a thread pool — desktop RDT-PC, Claude Code (bs3d-08)

Hotovo: test, který jednou spadl při plném běhu, nečekal na chybu v kódu, ale na vlákno. xUnit pouští testy na vláknech poolu a testy s `Parallel.For` ho přeplní. .NET pak na vytíženém stroji přidá další vlákno až po sekundě za každé běžící: naměřeno 23 s a 48 s na 24 vláknech, trpělivost testu je 30 s. `PoolHeadroom` dá poolu rezervu předem: nejdelší čekání v plné sadě kleslo z 8,6 s na 0,06 s.

⚠ Samotný pád se nepodařilo vyvolat, změřené je čekání, které k němu vede.

## 2026-12-02 — #1278 Teapot mezi dortíky je v kampani — desktop RDT-PC, Claude Code

Hotovo: prototyp nahradil Teapot (level 45, 40 střel, strop po 8 jako dosud; par 50 → 65 s). Majitel: „Ano, tento level s dortíky vypadá dobře!“, zbylo mu asi 13 ze 40. Sonda 26 střel (21–38), zavěšení 0 z 5.

Poučení: jeho 27 střel se rovná sondě. Figura čajníku zkratku nemá (sedmnáct skupin, žádný velký zásah), zkratku mají jen dortíky. Rozdíl mezi ním a sondou dělají zkratky, ne šikovnost obecně (#1279).

Otevřené: pět z deseti levelů Polární záře hotovo (Cat, Fish, Umbrella, Bell, Teapot). Další je Key; sklo nemá a figura je plochá.

## 2026-12-02 — #1252 vadný pixel a záře — desktop RDT-PC, Claude Code (bs3d-08)

Hotovo: statická půlka kontroly pro cizí ovladače. Jediný vadný pixel (NaN) udělal přes záři černý osmiúhelník přes půl obrazovky. Teď ho před září, rozostřením a rozmazáním pohybem zastaví `Finite()`. Argument `nancheck` vadné pixely počítá v Testbedu i ve hře: za 23 900 snímků ve všech scénách žádný, na Radeonu ani na WARP. Běžný obraz je ve třinácti kapitolách shodný na pixel.

⚠ Překladač zahodí `isfinite()` vždy a `saturate()` i `max(.., 0)` kolem sinu také. Ochrana ve zdrojáku tedy nestačí: piš `max(.., 1e-6)` a pusť `Tools/shader-sine-guards.py`. Na starých shaderech našel devět míst, dvě z nich s ochranou ve zdrojáku.

Otevřené: skutečný Intel nikdo nezkusil. Louka a Aurora mají při ssaa 1 pár pixelů se záporným světlem.

## 2026-12-02 — #1278 #1290 Teapot mezi dortíky, prototyp — desktop RDT-PC, Claude Code

Majitel (Concertina, třetí podoba): „je dobrý“, zbylo mu 17–20 z 28; „je to takový dort, zákusek: hodně hustých pater, která jsou různá“. Mechanismus přijat.

Hotovo: prototyp `TeapotCakes` (`Levels/Prototypes`, v žádné sadě): čajník beze změny, ve čtyřech rozích dortíky (dvě vrstvy korpusu, mezi nimi skleněný pás). Level tím dostal sklo. Sonda 25 střel (21–31) proti 18; při 40 střelách zavěšení 0 z 5. Stavitel pater (`DrawStack`) je společný s Concertinou.

⚠ Do dortíku širokého tři buňky se řetízky nevejdou: zazdily prostřední skleněnou kuličku a brána ho odmítla. V malém drží spodní vrstvu jen sklo.

⚠ Pole není v buňkách souměrné podle osy: zrcadlo buněk 1–4 je 13–16 a sebere okrajovou buňku.

Otevřené: majitel si prototyp zahraje (`C:\Users\panrd\AI\output\level-length\teapot.cmd`). Zbývá pět levelů kapitoly.

## 2026-12-02 — #1293 logo jako scéna v Blenderu: obrázek a animace — desktop RDT-PC, Claude Code

Hotovo: `Tools/logo-blender/build_logo.py` staví logo v Blenderu 4.2 (písmeno = kostra pod Geometry Nodes, jedna kůže), renderuje obrázek v libovolné velikosti a animaci 12,2 s: medaile zespodu, odhalení, dojezd kamery a dvě vlny nafouknutí. Návod a pasti: `Tools/logo-blender/README.md`.

Majitel (vše 2. 12.): písmo „bublinkové“, písmena nesmí vypadat „slepená“; pohyb kamery „až vláčný“; nafouknutí dvakrát, podruhé „když už kamera stojí“, a obrys jde s písmeny; světla se hýbou až do konce.

⚠ Věci klíčované zvlášť dorazí zvlášť a oko to čte jako trhnutí: dojezd je jeden podíl cesty s klíčem na každém snímku. ⚠ Lampa ztlumená přesně na nulu změní na tom snímku zrnění celého obrazu. ⚠ Před hodinovým renderem malý náhled v pohybu: pět dlouhých renderů bylo zastaveno po jeho poznámce.

Otevřené: verdikt majitele na animaci (`verdict-eye`). Blender 5.3 renderuje o 15 % rychleji, ale je to port, ne přepnutí.

## 2026-12-02 — #1290 Concertina utažená: řetízky po celém obvodu — desktop RDT-PC, Claude Code

Majitel (druhá podoba): po první střele do horního skla visel zbytek „na pár kuličkách“, mezi kuličkami velké mezery, „jako by se rozbíjela simulace“. Kreslit gumu nechce; „utáhnout to, přidat více kuliček, které ty pod nimi drží. Odpojování pater chceme, ale ať to vypadá uvěřitelně.“

Hotovo: čtvercová patra, řetízek z každé druhé buňky hrany (12 pod horním sklem místo 4), tři patra místo čtyř, každé se středem. Pod horním sklem visí 118 kuliček: 10 na řetízek, v nejhorším 20. Sonda 14 střel (9–19), zavěšení 0 z 5.

⚠ Článek se otevře asi o 0,0022 kuličky za každou kuličku, která na něm visí (pružiny 15 Hz). Počítat zátěž vlákna v nejhorším případě, držet ji pod asi 20.

Otevřené: majitel si prototyp zahraje (`concertina.cmd`).

## 2026-12-02 — #1291 siréna na klávesnici při prohře — desktop RDT-PC, Claude Code (bs3d-08)

Hotovo: přes červené pulzování přejíždí jednou za pulz světle červený paprsek (`KeyLightModel.Siren`), jako otáčející se maják. Bílá je jen uprostřed paprsku; zbytek klávesnice zůstává sytě červený.

⚠ LED svítí úměrně hodnotě, takže bílé stačí čtvrtina. Půlka je na G513 lososová.

Otevřené: verdikt majitele na klávesnici (agent ji nevidí, jdou na ni jen data z okna v popředí).

## 2026-12-02 — #1292 varování při posledních třech střelách — desktop RDT-PC, Claude Code (bs3d-08)

Hotovo: jednou za level, když zbudou tři koule: nápis přes zaměřovač, krátký pohled kamery na kuličky v hlavni, tři červené bliknutí klávesnice, zavibrování ovladače a tři údery jednoho tónu. Popis je v `docs/game-feedback/last-shots.md`.

Pohled na hlaveň majitel chtěl s „možná", proto jde vypnout (`barrelglance=off`) a patří pod řádek Drop camera. Na 1,16 s drží dělo i hodiny; výstřel ho přeskočí.

⚠ Varování nesmí přijít se stiskem spouště: koule dopadne do desetiny sekundy a nápis by zakryl, co udělala. Čeká 0,8 s klidu, nejdéle 2 s.

`shotsleft=<n>` začne level s daným počtem koulí (nic neposílá na žebříčky).

Otevřené: verdikt majitele (vzhled, zvuk, vibrace).

## 2026-12-02 — #1133 hejno v benchmarku měří stroj, ne kvalitu — desktop RDT-PC, Claude Code (bs3d-08)

Hotovo: hejno se kreslí vždy na Nízké kvalitě v 1080 řádcích a počítá se, o kolik zdraží snímek proti samotné scéně. Stolní počítač dává na Vysoké, Střední i Nízké totéž: 88 728 kuliček. Potato má vlastní číslo (40 385).

⚠ Výsledky z v0.7.0 a starší se s novými nesrovnávají (`method` 2 v JSON).

⚠ Měření ruší vše, co sahá na kartu. Před ním se domluv se sezeními, které kreslí, a okno hry nech minimalizované: klávesa v něm běh ukončí.

Otevřené: GTX 1060, notebook s Vega 10 a Pi 5 touhle metodou nikdo nezměřil. Na silné kartě je poslední krok útes (o 30 % víc kuliček stojí 1,5 až 2,8krát tolik) a příčinu nikdo nehledal.

## 2026-12-02 — #1296 laserové projektory stojí ve zlatém prstenci — desktop RDT-PC, Claude Code (bs3d-08)

Hotovo: zlatý prstenec sahá do trychtýře 1,4 hluboko (dřív 0,63) a nese projektory celé. Každý má zlaté lůžko: desku se šrouby, v ní misku a v misce železný čep. Lůžko kreslí stejný program jako prstenec, takže má v každé scéně jeho zlato.

Majitel: projektory „napůl stojí ve skle… To vypadá tak divně“; základna má být z prstence, „že by tam projektory prostě pasovaly“. Ohnutý okraj z #1295: OK.

⚠ Spáry mezi díly prstence začínaly na osách, takže jedna vedla přesně pod každý projektor (čtvercové úrovně je mají na 45°). Posunuté jsou o půl dílu, a **úhel se počítá od spáry**: kde přeskakuje, musí být spára, jinak se tam roztrhne kresba.

⚠ Malý díl kreslený programem prstence se taky rozpadl na šestnáct výsečí, dokud mu ten výpočet někdo nevypnul.

Otevřené: verdikt majitele na vzhled (stránka před/po).

## 2026-12-02 — #1290 Concertina: začíná ve výšce levelu, sklo na okraji pater — desktop RDT-PC, Claude Code

Majitel (první podoba): „nechápu, proč začíná tak příšerně vysoko“, před kanonem obrovská díra, mířil skoro kolmo a do mezipater se netrefil; „asi proto, že chceš hráče chránit před zhoupnutím, ale nad tím musí hráč uvažovat“. Level nezhodnotil, nebyl hratelný.

Hotovo: pole 20 pater (nejnižší kulička v 6.), patra se dolů zmenšují, sklo je prstenec na okraji spodního patra, řetízky dvou barev. Sonda 17 střel (14–21); při 28 střelách jedno rozdání z pěti prohrálo na čáře.

⚠ Bezpečí se nekupuje výškou: díra pod levelem je horší než riziko. Sklo musí být tam, kam se ze stanoviště dá střelit.

Otevřené: majitel si upravený prototyp zahraje (stejný spouštěč `concertina.cmd`).

## 2026-12-02 — #1295 ohnutý okraj zlatého prstenu nad sklem — desktop RDT-PC, Claude Code (bs3d-08)

Hotovo: límec prstenu leží po celé délce **nad** sklem trychtýře, pod sklo zapadne až jeho poslední kousek. Ohnutý okraj je teď stejné zlato ve všech scénách; dřív ho v průhledných zastíralo sklo a v těch s pevnou zemí ho schovala tmavá šachta. Kolize beze změny, shadery taky.

Majitel: prsten z #1287 „vypadá dobře“ (OK), a k němu „chtěl bych ten zlatý prstenec mít nad sklem trychtýře“.

⚠ Konec límce musí jít pod sklo strmě, jinak hloubka kreslí zuby (#423). Zaoblení před ním má vlastní prstenec vrcholů, jinak natočená normála hrany přebarví celý límec.

Otevřené: verdikt majitele na vzhled (stránka před/po).

## 2026-12-02 — #1294 čára uvnitř trychtýře — desktop RDT-PC, Claude Code (bs3d-08)

Hotovo: zmizela ostrá čára shora dolů uvnitř trychtýře, kterou majitel viděl na Louce, Poušti a v Big Topu (byla ve všech scénách s pevnou zemí). Kreslila ji tmavá šachta za sklem, ne sklo.

⚠ Renderer procedurálního meshe má **bílý odlesk s exponentem 16**, dokud mu ho někdo jménem nevypne (`SetMaterialSpecular`); nulový odlesk v parametrech scény znamená „neurčeno“. Na kuželu se odlesk na rozhraní světla utne podél přímky.

⚠ První vysvětlení (odlesk druhého světla na skle) znělo dobře a bylo špatně: úhel nesouhlasil o šest stupňů. Rozhodlo až `arena=` v Testbedu, jedna část po druhé.

## 2026-12-02 — #1290 skleněné jádro: prototyp Concertina — desktop RDT-PC, Claude Code

Hotovo: volný prototyp `Concertina` (`Levels/Prototypes`, v žádné sadě): čtyři pevná patra, mezi nimi skleněné trubky, patra navíc spojená volnými řetízky. Střela do skla vypustí vrstvu a spodek klesne, až se řetízky napnou. Sonda 16 střel (12–24), zavěšení 0 z 5, čára nikdy blíž než 4,2.

⚠ Řetízek z jedné kuličky je pod těžkým nákladem guma (pružiny 15 Hz): čtyři stejně velká patra spustila spodek o 9 a v jednom rozdání z osmi pod čáru. Patra se proto dolů zmenšují.

⚠ Čtyři řetízky nakreslené jedním pravidlem vyšly dvou délek (liché patro stojí o půl buňky vedle) a patro viselo nakřivo. Nakreslit jeden a otočit ho.

Otevřené: majitel si prototyp zahraje (`C:\Users\panrd\AI\output\level-length\concertina.cmd`, pod záznamem Anchor). Pak Teapot.

## 2026-12-02 — #1278 Bell mezi smyčkami je v kampani; sklo od Umbrelly dál — desktop RDT-PC, Claude Code

Hotovo: prototyp nahradil Bell (level 43, 54 střel, strop po 10): šest smyček s horní příčkou. Majitel: „délka je nyní dobrá, horní příčka je praktická“, zbylo mu asi 29 z 54. Sonda 43 střel (36–46), zavěšení 0 z 5.

Majitel (pravidlo): skleněné kuličky zařazovat do levelů od místa, kde je hráč poprvé uvidí (Umbrella, 42): ne nutně do každého, ale nezapomínat na ně. Sklo má i druhý užitek: dá se do něj „zahodit“ kulička, která se zrovna nehodí, bez ztráty násobiče (červená, dokud není vidět srdce zvonu).

Otevřené: v Polární záři sklo nemají Teapot, Key a Anchor. Další je volný prototyp skleněného jádra (#1290), pak Teapot.

## 2026-12-02 — #1287 prsten kolem trychtýře jako zlato — desktop RDT-PC, Claude Code

Majitel: není poznat, jestli je prsten kov, plast, nebo nátěr na betonu.

Hotovo na všech úrovních kromě Potato: vlastní program `InstancedInlaidGold` (kartáčované zlato z článků, pruhy světla, spára, ohmataný okraj). Tvar ani kolize se nezměnily. Cena +0,13 ms z běžného pohledu, +0,52 ms s prstenem přes celý obraz.

⚠ `logfps` ve Hře při 3840x1500 na zátěž karty nereagoval (Low vyšlo pomaleji než Ultra, prsten za půl milisekundy nebyl vidět). Cenu shaderu měř v Testbedu a nejdřív ověř, že se číslo při `ssaa=4` pohne. Stejně byla změřena i cena #1288, proto jsem ji z dokumentu vyškrtl.

⚠ Na poušti, pláži a savaně splývalo leštěné zlato s pískem (7 ΔE), mají starší a tmavší. Tabulka odstupů: `docs/scenes/drain.md`.

Otevřené: verdikt okem; přeměřit kola z #1288, až bude karta volná.

## 2026-12-02 — #1278 Bell: smyčky s horní příčkou, šest místo osmi — desktop RDT-PC, Claude Code

Majitel (prototyp s osmi smyčkami): baví, ale smyček je moc a level trvá dlouho; buď je předělat, aby šla každá sundat i jednou střelou („spojené vrchní patro“), nebo jich dát míň. Dohrál za asi 40 a 37 střel z 54, jednou mu kuličky došly.

Hotovo: každá smyčka má u skla horní příčku (jedna střela tam sundá celou), smyček je šest. Sonda 40 střel (39–42), zavěšení 0 z 5.

⚠ Zkratka sama level v rukou sondy prodlouží: horní příčka je další skupina (osm smyček s příčkou 49 střel proti 42). Kde zkratka není, hraje majitel stejně jako sonda; kde je (Umbrella), o třetinu až polovinu kratší.

Otevřené: majitel si upravený prototyp zahraje (stejný spouštěč `bell.cmd`).

## 2026-12-02 — #1288 stín uvnitř kol děla — desktop RDT-PC, Claude Code

Majitel: ve světlých scénách je mezerami mezi válečky kol vidět na světlé disky, jako by světlo dopadalo až dovnitř.

Hotovo na všech úrovních kvality kromě Potato: vnitřek kola (plechy, náboj) nese v modelu jedno číslo zakrytí, válečky dostávají směr, kde mají okolí (`InstancedModelRenderer.Enclosed`, `EnclosedVS`). Čísla jsou z výpočtu paprsků a `WheelEnclosureTests` ho opakuje. Cena: údaj „7,46 ms před i po“ neplatí, viz zápis #1287.

⚠ Zastínění dílu, který se v sedle otáčí, nejde zapéct do jeho vrcholů: co ho kryje, se neotáčí s ním.

⚠ Debug build Game startuje o 3–4 s déle než Release; při měření startu porovnávej stejné konfigurace.

Otevřené: verdikt okem; v protisvětle (hory, poušť) válečky splývají s mezerou; Potato má disky dál světlé.

## 2026-12-02 — #1283 shluk se uvolní už v průletu — desktop RDT-PC, Claude Code

Majitel: mapa při úvodním průletu visí pod stropem a nedotýká se ho, ke sklu se „přisaje“ teprve se startem hry.

Hotovo: shluk se uvolní 4,5 s před předáním kamery, na začátku posledního záběru (`ChapterIntro.RELEASE_LEAD_SECONDS`, `HoldsCluster`), a svět se od té chvíle krokuje i pod průletem. Přeskočení ho uvolní hned, benchmark ho drží až do předání, aby měřil totéž co dřív. Mezera je celá koule (1,0): nahoře je za 0,45 s, v klidu asi za 2 s.

⚠ Uvolnění stojí kdekoli jeden snímek 18–20 ms. Po prologu padne na střih, v průletech, které přistávají (louka, poušť, Big Top, města), doprostřed letu.

Otevřené: verdikt okem; telefon a Pi neměřeny.

## 2026-12-02 — #1281 hudba pauzy v nastavení — desktop RDT-PC, Claude Code

Majitel: „Ten zvuk hry by se mohl ozvat pouze pokud je uživatel na stránce s nastavením zvuku, jinak ta pause music, pokud je pause.“

Hotovo: téma levelu i zvuk scény se v pauze vrátí jen na záložce AUDIO (`SettingsPage.ShowsAudio`), na ostatních záložkách a stránkách hraje smyčka pauzy. `actions=` umí i `pause`, `settings`, `tab:<jméno>` a `back`.

Hudbu `captureaudio` nenahrává, ale hlasitosti při něm běží skutečné a zařízení mlčí: dočasná sonda, která vypisuje hlasitost hlasů, ověří přepínání hudby potichu.

## 2026-12-02 — #1278 Bell mezi smyčkami, prototyp — desktop RDT-PC, Claude Code

Hotovo: prototyp `BellSwags` (`Levels/Prototypes`, v žádné sadě): zvon beze změny, kolem něj osm smyček zavěšených za oba konce (dvě azurová vlákna, purpurová příčka). Přestřižená na jednom konci se zhoupne na druhém. Sonda 42 střel (38–44) proti 20; při 54 střelách a stropu po 10 zavěšení 0 z 5.

⚠ Uvolněný kus je řetěz dlouhý jako vlákno i příčka dohromady (příčka 1 na kuličku, vlákno 0,71). O patro delší smyčky se v jednom rozdání z osmi zhouply o 4,2 a skončily 0,8 nad čárou. Kus, který se dá uvolnit, nesmí být delší, než je figura hluboká.

Otevřené: majitel si prototyp zahraje (`C:\Users\panrd\AI\output\level-length\bell.cmd`, pod záznamem Umbrella: hraje `summit-ascent`, ne hudbu Bellu). Zbývá šest levelů kapitoly.

## 2026-12-02 — #1282 prolínání detailu stromů v úvodu Polární záře — desktop RDT-PC, Claude Code

Majitel: líbí se mu „dithered cross-fade“; zjednodušené LODy mají být „tvarem/barvou více“ jako detailní, špice jsou „světlejší než potom smrky“.

Hotovo: blízká a daleká koruna i špice a její smrk se prolínají ditherem (`CrossFade.fxh`, `ForestPasses`). Daleká koruna je blízká s každou druhou větví. Špice (`StandSpruceMesh`) má proporce a barvu svého smrku: plocha 1,56× → 1,00×, jas 1,40× → 1,01×. Skoky v průletu na Ultra 2141 → 167. Cena ve hře: Ultra +0,26 ms, High +0,23, Low +0,05.

⚠ Největší skoky nebyly stromy, ale jejich stíny: strom mimo obraz vrhal jinou korunu než v obraze. Nález z issue (koruny) byl jen část.

⚠ `fardetail=` platí v Testbedu jen uvnitř `alt=`; samotný se tiše ignoruje a snímek je High.

Ostatní úvody natočené: Louka a Savana nic neskáčou, Les 164 → 144 (zbytek jsou střihy).

Majitel (verdikt): „Vypadá to OK!“; zavřeno. Otevřené: APU neměřeno.

## 2026-12-02 — #1278 #1289 Umbrella v dešti je v kampani — desktop RDT-PC, Claude Code

Hotovo: prototyp nahradil Umbrellu (level 42, 54 střel, strop po 10). Majitel: déšť baví, deštník je vidět, délka akorát; **skleněné rampouchy z deštníku pryč, sklo má být jen déšť**. Bez nich 424 kuliček, 33 skupin, 40 skla; sonda 39 střel (36–41), zavěšení 0 z 5. Jemu zbylo z 54 asi 27 a 32 (zapsáno na #1279).

⚠ `--play=`/`--playfile=` hraje level sady pod rozpočtem z commitnutého `Levels.json`: po zvýšení rozpočtu v návrhu tři rozdání „došly střely" přesně na starých 36. Nejdřív přegenerovat sadu.

⚠ Prototyp spuštěný pod cizím záznamem (`level=Ship`) hraje hudbu místa toho záznamu: majitel slyšel `summit-postrock` (v kampani jen Guitar), ne hudbu Umbrelly. Nelíbí se mu, přegenerovat: #1289.

Otevřené: další je Bell.

Majitelův nápad (#1290): skleněné jádro v hustém levelu, po vyprázdnění se tvar propadne. ⚠ Změřeno: vyprázdněné těleso se samo neprotáhne (uzavřená slupka drží kouli, osm dílů jen zavře mezery). Pohne se jen díl na jedné kuličce, který sklo drželo. Zkusit na volném prototypu, pak Teapot.

## 2026-12-02 — #1278 Umbrella v dešti, prototyp — desktop RDT-PC, Claude Code

Hotovo: prototyp `UmbrellaRain` (`Levels/Prototypes`, v žádné sadě): deštník beze změny, kolem něj osm šňůr deště po obvodu pole, azurové články a skleněné kapky po dvou. Sonda 42 střel (39–48) proti 16; při 54 střelách a stropu po 10 se nezavěsil ani jednou z 5.

⚠ Sklo je délka, kterou počet skupin neukáže: kapka není barevná skupina, a přesto stojí střelu. Dvanáct šňůr dalo 56 střel (nad cílem), osm 42. Délku levelu se sklem číst ze sondy.

Otevřené: majitel si prototyp zahraje (`C:\Users\panrd\AI\output\level-length\umbrella.cmd`, pod rozpočtem Ship), pak nahradí Umbrellu s novým rozpočtem. Zbývá sedm levelů kapitoly.

## 2026-12-02 — #1278 Fish nakreslený na délku je v kampani — desktop RDT-PC, Claude Code

Hotovo: prototyp `FishShoal` je teď level Fish (41): ryba s plátnem beze změny (`FishFigure`), osm rybek na zlatých vláknech; rozpočet zůstal (46 střel, strop po 9), par 60 s místo 35. Prototypový soubor je pryč.

Majitel (zahrál si prototyp): „vypadá to i hraje se to dobře“; s „cancourky“ je level „rozmanitější“: dřív hráč „relativně nudně sestřeloval pruhaté plachtovité pozadí“, teď musí „více pohybovat kanonem a střídat, na co střílí“.

⚠ K čemu zavěšený kus je: cíle jiného druhu rozmístěné kolem obrazu, aby se dělo hýbalo. Ryby v nich neviděl.

Otevřené: Umbrella a dalších sedm levelů kapitoly; měření scény „on Fish“ v `aurora.md` jsou na starém Fish (368 kuliček); webový klip Fish při příštím vydání přetočit.

## 2026-12-02 — #1278 Fish mezi hejnem, prototyp — desktop RDT-PC, Claude Code

Majitel: redraw pokračuje kapitolou Polární záře („Ano, pokračuj 1“), každý level s jiným druhem zavěšeného kusu.

Hotovo: prototyp `FishShoal` (`Levels/Prototypes`, v žádné sadě): ryba s plátnem beze změny, osm plochých rybek na zlatých vláknech. 40 skupin, sonda 33 střel (25–40) proti 12; při 46 střelách a stropu po 9 se nezavěsil ani jednou z 5.

⚠ Plátno přes celou šířku pole: cokoli visí před ním, zakrývá figuru. Místo je jen na okrajích plátna a pod figurou (kus visí za plátnem, které schová jeho vlákno). ⚠ Vodorovný kus se po zásahu do ocasu překlopí a propadne o 1,6; svislý ne. Podrobně `levelgen-design-lessons.md`.

Otevřené: majitel si prototyp zahraje (`C:\Users\panrd\AI\output\level-length\fish.cmd`), pak nahradí Fish. Zbývá osm levelů kapitoly.

## 2026-12-01 — #1278 Cat nakreslený na délku je v kampani — desktop RDT-PC, Claude Code

Hotovo: prototyp `CatLanterns` je teď level Cat (44): kočka beze změny (`CatFigure`), osm šňůr po dvou „lampionech“, plátno ve svislých pruzích; 44 střel, strop každých 9 (bylo 30 a 7). 38 skupin, sonda 31 střel. Prototypový soubor je pryč.

Majitel (zahrál si prototyp): „dobrá šablona“, kolem černé kočky „zajímavé a zábavné“, level trvá desítky vteřin, „alespoň při prvním hraní“. Lampiony v tom neviděl: „slaninové lalůčky, červenožluté pružky“.

⚠ Zavěšený kus nemusí být poznat jako to, čím ho autor nazval. Nic na tom nestavět.

⚠ Širší level zakryl maják scény Sea (`SeaTrafficTests` čtou všechny levely): maják posunut z −1,30 na −1,24. Další širší levely na něj narazí znovu.

Otevřené: další level stejnou šablonou (Poušť); tabulka stropů skóre pro Pi při vydání (nový klíč tabulky Cat).

## 2026-12-01 — #1280 nepřesný argument hru nespustí a řekne proč — desktop RDT-PC, Claude Code

Hotovo: `Program.Start` před otevřením okna odmítne spuštění s argumentem, který není přesný (neznámé jméno, špatná hodnota, `level=`/`preview=` bez levelu, `levelfile=`, který není nebo není level). Řádky `[args] Refused '<argument>': <důvod>`, kód 2, člověku okno se zprávou (`LaunchRefusal`). Běh bez obsluhy (`shot=`, `capture=`, `logfps`, `nofocuspause`, `checkargs`, nebo `BS3D_UNATTENDED`) okno nedostane. Nový `checkargs` řádek jen ověří.

Majitel: nejdřív se jen ptal, co je lepší, a upozornil, že hláška učí hráče argumenty metodou pokus–omyl. Pak rozhodl: hlášky chce, „dává to smysl i pro tvoje další instance; ve hře se nehraje o ceny ani o peníze“.

⚠ Otázka majitele není zadání: odpovědět a zvážit rizika, stavět až na pokyn. Jeho otázku jsem zapsal jako rozhodnutí a začal kódovat.

⚠ Dřív chybný argument tiše hrál něco jiného (první level, náhradní pyramidu). Spouštěč ověř `checkargs`.

Otevřené: seznamy uvnitř argumentů (`powerups=`, `wildcard=`) se pořád čtou shovívavě.

## 2026-12-01 — #1278 `levelfile=` se najde i vedle hry — desktop RDT-PC, Claude Code

Hotovo: relativní `levelfile=` se čte proti složce, odkud hra startuje, a když tam soubor není, proti složce hry (`LevelFilePath`, `LevelFilePathTests`). `Tools/quiet-capture.ps1` má `-WorkingDirectory`, aby šel běh spustit tak, jak ho spouští skript odjinud.

⚠ Level, který se nenačte, běh nezastaví: log řekne `[levels] Failed to load` a hraje se náhradní pyramida pod jménem a rozpočtem položky sady. Majitel dostal spouštěč s relativní cestou a místo prototypu viděl „náhodný pyramidový level na meadows“. `quiet-capture` startuje hru z její složky, takže můj test chybu zakryl: spouštěč ověřuj ze složky, kde leží.

Majitel: `@echo off` ve spouštěčích nechce, klidně si přečte, co se pouští.

## 2026-12-01 — #1278 #1279 délka z čitelných skupin: prototyp kočky mezi lampiony — desktop RDT-PC, Claude Code

Hotovo: `Game/Levels/Prototypes/CatLanterns.json` (`CatAmongLanterns`), první level kreslený na délku: kočka z Cat beze změny, kolem ní osm šňůr červených lampionů na zlatých vláknech, plátno v klidných svislých pruzích. 38 skupin, sonda 31 střel (29–34) proti 11 u Cat. Hraje se `level=Crown levelfile=Levels\Prototypes\CatLanterns.json`. Nový nástroj `Research/Level-Length/pieces.py`.

Majitel: přebarvení tvaru do „cihel“ zamítnuto („náhodné změtě kuliček“, při 42 skupinách „jenom jsem náhodně pálil“); levely se překreslují jeden po druhém, bez termínu („klidně ať to trvá rok“). Kočku (černý tvar s průhlednýma očima) chce zachovat, plátno se měnit smí. Na Věži mu vždy přebývá hodně kuliček (#1279).

⚠ Zavěšený kus se nesmí ničeho dotýkat, jinak ho mřížka přiváže a nehoupe se. Šňůry za sebou splývají v jeden shluk.

Otevřené: majitelův verdikt k prototypu; teprve potom další levely.

## 2026-12-01 — #1276 #358 rychlejší přísun stropu; rotace deníku — desktop RDT-PC, Claude Code

Hotovo: přísun (modré kroky) jde po dvou krocích na jedno uvolnění a dvojnásobnou rychlostí (`FEED_STEPS_A_RELEASE`), takže zvuk, záblesk i vlna drží svůj rytmus a sloup je dole za polovinu času (12 pater: 3,1 s místo 6,3). Červený krok je beze změny. Deník: říjen a listopad přesunuty do archivu (listopadová rotace se nikdy neudělala).

Majitel (dohrál všechny vysoké levely Hor): snižování stropu je teď dobré, kameru měnit nechce, hudba zněla dobře, power-upy užitečné; přísun „o trochu rychlejší, občas jsem čekal“. K rozhoupání: „chceme, aby byla fyzika vidět, to je jádro hry“.

⚠ Rozhoupání po posuvu není vada, kterou je třeba tlumit. Změřeno: 3× je 2,1 s (zhoupnutí 0,45), 4× 1,6 s.

Otevřené: #1278 (jak přebarvovat levely na délku) čeká na majitelovo zahrání tří kopií Cat.
