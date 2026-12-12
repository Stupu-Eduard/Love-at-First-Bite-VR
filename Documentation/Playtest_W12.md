# Playtest W12 — Love at First Bite VR

**Responsabil:** Firtescu Sebastian (Task 10 din `Sprint_W12.md`)
**Când:** duminică 13.12, pe build-ul APK făcut sâmbătă 12.12 (feature freeze)
**Țintă DoD:** cel puțin 3 persoane termină o rundă fără ajutor, 10 minute fără disconfort, ~72 FPS.

---

## 1. Pregătire (înainte să vină testerii)

- [ ] APK-ul de sâmbătă instalat pe Quest 2, versiunea notată mai jos.
- [ ] Headset încărcat (> 80 %), lentile curățate, zonă de joc (Guardian) de minim 2 × 2 m.
- [ ] OVR Metrics Tool (sau Developer Hub) pornit pentru FPS.
- [ ] Casting pe laptop / telefon, ca să vedem ce vede testerul.
- [ ] O foaie (sau formularul de mai jos) pentru fiecare tester.
- [ ] Șervețele dezinfectante pentru headset între testeri.

| Build | Commit | Data |
|---|---|---|
| | | |

## 2. Reguli pentru cel care observă

- Nu explicăm nimic după ce începe runda. Spunem doar: *„Ai o întâlnire diseară și trebuie să gătești. Fă ce crezi tu."*
- Dacă testerul e blocat mai mult de ~60 s, notăm momentul și abia apoi îl ajutăm (runda nu mai contează ca „fără ajutor").
- Notăm ce face și ce spune, nu ce credem noi că a vrut.
- Oprim imediat dacă spune că îi e rău.

## 3. Scenariul rundei

1. Meniu principal → pornește jocul.
2. (Dacă e activ) tutorialul.
3. Citește comanda de pe perete.
4. Ia ingredientele din frigider.
5. Taie carnea / ciupercile pe tocător.
6. Pune tigaia pe ochi, aprinde focul (knob).
7. Pune ingredientele în tigaie, condimentează, întoarce carnea.
8. Pune mâncarea pe farfurie.
9. Ecranul final: stele, motive, *Încearcă din nou*.

## 4. Ce urmărim, pe task-uri

| Task | Ce verificăm | Semn că merge |
|---|---|---|
| 1 Haptic | Simte prinderea, tăiatul, knob-ul, tigaia fierbinte | Reacționează / comentează la vibrații |
| 2 Indicator de gătit | Înțelege bara de deasupra fiecărui ingredient | Scoate carnea când markerul e pe verde; întoarce carnea când clipește banda galbenă de jos |
| 3 Comandă vizibilă | Știe ce are de gătit fără să întrebe | Se uită la tichet, bifele apar |
| 4 Ecran final | Înțelege de ce a primit stelele | Poate spune motivul (crud / ars / timp) |
| 5 Hint-uri | Hint-ul apare când e blocat și îl ajută | Se deblochează în < 20 s după hint |
| 6 Muzică | Muzica nu deranjează, tick-ul crește tensiunea | Observă presiunea timpului |
| 7 Telefon | Citește mesajele, le găsește amuzante | Zâmbește / comentează |
| 8 Confort | Fără greață, înălțimea corectă, snap turn ok | Scor confort ≥ 4 / 5 |
| 9 Performanță | ~72 FPS, fără sacadări la fum | FPS minim notat |

### Confort și performanță (taskurile 8 și 9)

În Unity, deschide `Assets/Scenes/SampleScene.unity`, pornește **Play** și dă click în fereastra **Game**. Pentru mers și rotire, selectează **Primary 2D Axis** în simulator (tasta `1` dacă este selectat alt mod).

| Acțiune | Simulator | Quest 2 | Ce urmărești |
|---|---|---|---|
| Mers | Ține `Left Shift` și apasă `W/A/S/D` | Joystick stâng | Marginile imaginii se întunecă în mers și revin treptat când te oprești. |
| Rotire | Ține `Space` și apasă scurt `A` sau `D` | Joystick drept, scurt spre stânga sau dreapta | Imaginea se rotește cu 45° la o apăsare scurtă. |
| Ridicare / coborâre | `Page Up` / `Page Down` | `Y` / `X` pe controllerul stâng | Camera și mâinile se deplasează împreună câte 5 cm. Setarea se păstrează la următoarea rundă. |

#### Build Android pentru colegul cu Quest 3

1. Ia ultima versiune a branchului `W12-Tasks6&8` și notează commitul cu `git rev-parse --short HEAD`. Dacă ai deja branchul local, în PowerShell poți folosi `git switch 'W12-Tasks6&8'` și apoi `git pull --ff-only`.
2. Deschide proiectul cu **Unity 6000.3.25f1**. În Unity Hub, instalarea acestei versiuni trebuie să includă **Android Build Support**, **Android SDK & NDK Tools** și **OpenJDK**.
3. Rulează **Tools → Love at First Bite → Validate Build** și verifică în Console mesajul `[Validate] ALL CHECKS PASSED.` (verifică scenele, iluminarea baked + light probes, profilul `Mobile` fără umbre realtime / HDR off / 4x MSAA, OpenXR Single Pass Instanced + Foveated Rendering și profilurile de controllere Touch / Touch Plus).
4. În **File → Build Profiles**, activează platforma **Android**. În **Scene List**, verifică dacă sunt bifate `MainMenu` și `SampleScene`, în această ordine.
5. Conectează casca prin USB, cu **Developer Mode** activ, și acceptă cererea de depanare USB în cască. Selectează casca la **Run Device**. Lasă **Development Build** și **Build App Bundle** debifate și apasă **Build And Run** pentru a instala APK-ul de test (apare în **Unknown Sources** ca **Love at First Bite VR**).

#### Măsurarea pe cască (10 minute)

1. În **OVR Metrics Tool**, activează **Report Mode** pentru înregistrare. În HUD afișează **App FPS**, rata de refresh, timpul CPU/GPU și cadrele întârziate (*stale frames*). Pornește APK-ul instalat direct pe cască. [Ghidul Meta pentru OVR Metrics Tool](https://developers.meta.com/vr/documentation/unity/ts-ovrmetricstool/)
2. Începe cronometrul când intri în bucătărie. În primele 2 minute mergi și rotește-te, apoi privește plita cel puțin 30 s cu tigaia fără fum. Verifică dacă blatul, mâinile și ingredientele se văd bine.
3. În următoarele 4 minute pune o ciupercă în tigaie și ține-o pe aceeași parte cu focul pe **High**. Profilul de gătit o arde după aproximativ 24 s de contact continuu. Privește plita din același loc cel puțin 30 s cu fum și alarma pornită. Notează momentele la care începe și se oprește fumul, ca să le poți găsi în înregistrare.
4. Până la minutul 10 oprește focul, urmărește cum se sting ultimele particule, reaprinde focul și continuă runda normal. Salvează raportul CSV. Notează FPS-ul obișnuit și minim în fiecare interval și durata scăderilor sub 72. Bugetul pentru 72 FPS este de **13,9 ms pe cadru**. Înregistrează rata de refresh efectivă a căștii chiar dacă diferă de 72 Hz.

| Model / commit / refresh (Hz) | Interval | App FPS obișnuit / minim | CPU / GPU (ms) | Timp sub 72 FPS / cadre întârziate |
|---|---|---|---|---|
| | Fără fum | | | |
| | Cu fum și alarmă | | | |
| | Sfârșitul rundei | | | |

Atașează CSV-ul și notează eventualul disconfort. Rezultatul colegului se consemnează la **Quest 3**. Pentru criteriul de acceptare din sprint se repetă aceeași rundă pe **Quest 2**.

### Indicatorul de gătit (Task 2): ce trebuie să priceapă testerul

- Bara mare: roz (crud) → portocaliu (aproape) → **verde (gata)** → roșu închis (ars). Markerul alb arată cât de gătit e.
- Cele două benzi subțiri de dedesubt: sus = fața de deasupra, jos = fața de pe tigaie.
- Banda de jos clipește **galben** → e momentul să întorci carnea.
- Markerul pulsează **verde** → ambele fețe sunt gata, scoate-o.
- Markerul clipește **roșu** → se arde în curând.

Întrebăm după rundă (fără să-i explicăm înainte): *„Ce credeai că arată bara de deasupra cărnii?"*

## 5. Formular per tester

Copiază blocul pentru fiecare tester.

```
Tester #__   Nume/inițiale: ______   A mai jucat VR? da / nu   A mai jucat jocul? da / nu

Runda terminată:            da / nu       Fără ajutor: da / nu
Durata rundei:              __:__
Stele obținute:             1 / 2 / 3     Motive afișate: ____________
Unde s-a blocat (moment + ce):
  - 
  - 
A înțeles indicatorul de gătit?   deloc / parțial / complet
  - a întors carnea la semnal?    da / nu
  - a scos-o pe verde?            da / nu
Hint-urile l-au ajutat?           da / nu / n-au apărut
Confort (1 = rău, 5 = perfect):   1 2 3 4 5
Greață / amețeală:                nu / puțin / da (la minutul __)
FPS minim observat:               ___
Bug-uri văzute:
  - 
Ce i-a plăcut cel mai mult:
Ce l-a enervat cel mai mult:
Citat:
```

## 6. Rezultate (se completează duminică)

| # | Terminat fără ajutor | Stele | Confort | A înțeles indicatorul | Bug-uri |
|---|---|---|---|---|---|
| 1 | | | | | |
| 2 | | | | | |
| 3 | | | | | |
| 4 | | | | | |

**DoD atins?** ≥ 3 runde fără ajutor: ☐ · 10 min fără disconfort: ☐ · ~72 FPS: ☐

## 7. Bug-uri găsite → acțiuni

| Bug | Severitate (blocant / mare / mic) | Responsabil | Rezolvat |
|---|---|---|---|
| | | | |
