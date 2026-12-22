# W13 — Emma vine la cină

**Love at First Bite VR · Propunere pentru echipă**
Cerința de la facultate este să închidem bucla de joc. Emma apare în bucătărie și reacționează la farfurie. Calendarul și responsabilitățile sunt propuse, termenul oficial rămâne de confirmat.

## Ce arătăm la demo

1. Play Game → trezire → notificarea Emmei. Exact atunci pornesc cele 10 minute. Mesajul se poate ignora fără penalizare.
2. Jucătorul gătește friptura pe ambele părți și ciupercile, apoi le așază pe aceeași farfurie. Ochiurile plitei rămân indicații. Tichetul confirmă fiecare ingredient gătit corect aflat pe farfurie.
3. Când ambele bife sunt active, evidențiem clopoțelul și afișăm „Ring the bell to serve”. Dacă există și ceva ars, avertizarea „Remove burned food to avoid losing a star” are prioritate. Actualizăm indicația dacă se schimbă farfuria. Clopoțelul funcționează oricând în rundă.
4. Clopoțelul sau 00:00 încheie gătitul. Salvăm rezultatul o singură dată. Se aude o bătaie la ușă, iar un indiciu vizual arată direcția dacă jucătorul e întors. Emma apare într-un loc fix din bucătărie, privește farfuria, apoi jucătorul. Camera rămâne sub controlul jucătorului.
5. Emma face un gest și spune o replică scurtă, subtitrată în engleză. Propunem 4–6 secunde pentru sosire și reacție. Apoi apar stelele, motivele și o sugestie pentru următoarea rundă. Replica rămâne lizibilă pe panou dacă jucătorul a ratat-o.
6. Retry reîncepe direct în bucătărie cu 10:00 și stare curată. Main Menu permite un nou Play Game cu intro. Tutorialul păstrează intrarea directă și reluarea în modul său.

## Cum facem reacția specifică farfuriei

Folosim stelele din ServedOrder.Stars pentru gest și conținutul farfuriei pentru replică. Rating-ul separat 0–100 nu decide reacția. Păstrăm o stea de bază, câte una pentru fiecare componentă corectă și o singură penalizare de o stea pentru orice număr de bucăți arse, minimum o stea. Timpul expirat schimbă titlul, fără penalizare suplimentară.

| Caz de demo | Stele | Reacție propusă | Ce poate face jucătorul |
|---|---|---|---|
| Ambele corecte | 3 | Zâmbește. “Okay, you cook. I’ll do the dishes.” | Poate reveni la meniu sau rejuca |
| Friptură corectă, lipsesc ciupercile | 2 | Privește farfuria. “Did you eat my mushrooms?” | Adaugă ciupercile |
| Ambele corecte și două bucăți arse | 2 | Ridică o sprânceană. “I’ll just eat around the crispy bits.” | Scoate bucățile arse |
| Friptură crudă, nimic altceva | 1 | Ezită. “Can we put that back in the pan?” | Gătește ambele părți |
| Farfurie goală la 00:00 | 1 | Zâmbește ironic. “So… pizza?” | Pune mâncarea pe farfurie înainte de expirare |

Ordinea pentru alegerea replicii este farfurie goală, ars, componentă insuficient gătită, componentă absentă, succes. Distingem „crud” de „lipsește” prin stări din ServedOrder, fără analizarea textului Summary(). Verificăm și cazul invers, doar ciuperci corecte. Fumul și mesajele nu introduc alte penalizări în stele.

## Taskuri propuse

| ID | Responsabil propus | Livrabil și criteriu de acceptare | Depinde de |
|---|---|---|---|
| 1 | Tarca | KitchenRound înregistrează PlateResult și timpul o singură dată, declanșează OnMealServed, apoi așteaptă reacția înainte de ShowResult. Dacă prezentarea lipsește sau se blochează, panoul apare automat în cel mult 8 s. | — |
| 2 | Sescu | Verifică modelul, licența, materialele și bugetul pe Quest. Pregătește prefab Emma și CrushSpawnPoint în bucătărie. Testează de la plită și de la clopoțel. | — |
| 3 | Stupu | Pregătește privirea spre farfurie și trei gesturi distincte. Notifică finalul animației. Poate începe cu un model provizoriu. | 1, 2 pentru integrare |
| 4 | Gheoca | Scrie replicile în engleză și subtitrările, adaugă sunet la ușă și reduce muzica. Oprește mesajele de gătit și semnalele de timp după servire. | 1, exemplele de mai sus |
| 5 | Tarca | Adaugă Main Menu, păstrează Retry și leagă sugestia de rezultatul salvat. Verifică două runde consecutive, inclusiv revenirea la Play Game. | 1 |
| 6 | Firtescu | Verifică obligatoriu întoarcerea fripturii, bifele și indicația de servire. Coordonează playtestul și notează blocajele. | 1 pentru testul complet |
| 7 | Sescu + echipa | Integrare în SampleScene, APK și măsurare pe Quest 2. Un singur integrator pentru scenă. | 1–6, 8 |
| 8 | Firtescu | **Fixarea temporară a ingredientelor pe tocător.** Când jucătorul lasă carnea sau ciupercile pe tocător, acestea rămân stabile la contactul cu cuțitul. Bucățile rezultate rămân pe tocător și se desprind individual când jucătorul le apucă. | — |

## Ordinea de lucru propusă

- **Ziua 1** — Verificăm versiunea comună față de branchul local ecbab43, disponibilitatea modelului și locul din scenă. Stabilim cine încheie reacția. Simulăm finalul cu un obiect provizoriu și o subtitrare.
- **Zilele 2–3** — Lucrăm în paralel la personaj, gesturi, sunet, tichet și navigare. Până la finalul zilei 3 trebuie să putem juca două runde consecutive pe PC.
- **Ziua 4** — Build pe Quest 2 și playtest. Dacă animațiile întârzie, păstrăm Emma vizibilă, un gest simplu și replici diferite pentru fiecare rezultat.
- **Ziua 5** — Reparăm blocajele, repetăm demo-ul și înregistrăm o rundă reușită și una imperfectă. Rețetele noi, dificultățile, vocea înregistrată și clasamentele rămân în afara planului de bază.

## Verificări pentru predare

- [ ] PC și Quest 2 — așezăm pe rând carnea și ciupercile pe tocător. La o atingere ușoară și la tăieri ferme succesive, ingredientele și feliile rămân pe tocător. Ridicăm fiecare bucată separat și verificăm că se comportă normal în tigaie și pe farfurie.
- [ ] PC, EditMode — toate cazurile din tabel, limita de o stea, prioritatea replicilor și lipsa unei penalizări suplimentare la 00:00.
- [ ] PC, PlayMode — notificare și pornire în același cadru, termen la +600 s. Clopoțel apăsat repetat sau exact la expirare produce o singură Emma și un singur rezultat.
- [ ] PC — farfuria modificată după servire nu schimbă verdictul. Nu apar alarme noi, mesaje întârziate sau hinturi peste final. Panoul funcționează și dacă animația nu semnalează terminarea.
- [ ] PC — încercăm Retry, Main Menu → Play Game și Tutorial. Verificăm farfuria, timpul, telefonul, alarmele și absența unei a doua Emma.
- [ ] Quest 2 — testăm vizibilitatea când jucătorul privește în altă direcție, distanța față de Emma, citirea subtitrărilor și apăsarea butoanelor. Măsurăm ținta W12 de 72 FPS inclusiv la apariția personajului.
- [ ] Playtest propus — cel puțin trei persoane termină fără ajutor. Notăm dacă au găsit clopoțelul, au observat-o pe Emma, pot explica rezultatul și pot începe o nouă rundă. Pentru fiecare blocaj notăm momentul și acțiunea observată.

## Repere

- [Sprint W12](Sprint_W12.md) și [fișa de playtest](Playtest_W12.md). Rezultatele din fișa locală sunt necompletate. Indiciile de servire sunt ipoteze de verificat.
- [Cook-Out](https://www.resolutiongames.com/cookout) folosește comenzi vizibile lângă clienți. Adaptăm ideea prin apropierea indicației de servire de clopoțel.
- [Ghidul Android XR](https://developer.android.com/design/ui/xr/guides/get-started) recomandă feedback pentru acțiuni și sunet poziționat în spațiu. Aplicăm aceste idei la sosirea Emmei și verificăm pe Quest.
