# Sprint Week 12 — Experiență mai plăcută (Enjoyability)

**Proiect:** Love at First Bite VR
**Durată:** 7 → 14 dec 2026 (deadline **luni 14.12**, ~5-7 zile de lucru)
**Echipă:** Firtescu Sebastian · Stupu Eduard · Tarca Catalin · Sescu Tiberiu · Gheoca Razvan

> Mecanicile de bază există (gătit, sear, unt/condimente, fum + alarmă, tutorial, audio, telefon, scor farfurie, meniu). În 5 zile nu facem mecanici mari: facem jocul **clar, satisfăcător și rejucabil**, plus 2–3 elemente noi mici care îl fac mai „jucabil".
> **Crush-ul / NPC-ul (personajul propriu-zis) NU intră aici, e mutat pe sprintul următor.** Pregătim doar locul lui (vezi §6).

## 1. Obiectiv

Pe 14.12 demo-ul trebuie să arate că cineva care nu a mai jucat:
1. înțelege ce are de făcut (comandă, hint-uri, indicator de gătit);
2. simte că acțiunile contează (sunet, haptic, vizual);
3. primește un final satisfăcător (stele, motive, retry);
4. nu are disconfort pe Quest 2.

## 2. Scope (ce intră până luni)

| # | Task | Tip | Efort | Responsabil |
|---|---|---|---|---|
| 1 | **Haptic feedback**: prindere, tăiat, knob, tigaie fierbinte, sfârâit | polish | mic | Stupu |
| 2 | **Indicator de gătit** (inel/bară discretă deasupra tigăii: Raw → Cooked → Burned) | clar | mediu | Firtescu |
| 3 | **Comandă vizibilă**: tichet/ecran pe perete cu ce trebuie gătit (steak, ciuperci, ochiuri) + bifă când e pe farfurie | **nou** | mediu | Tarca |
| 4 | **Ecran final îmbunătățit**: 1–3 stele, motivele (crud / ars / timp), buton *Încearcă din nou* | **nou** | mediu | Tarca |
| 5 | **Hint-uri contextuale** dacă jucătorul stă blocat ~20 s (reutilizăm `TutorialManager`) | clar | mediu | Stupu |
| 6 | **Muzică de fundal** + ritm mai rapid / tick când scade timpul | polish | mic | Gheoca |
| 7 | **Mesaje amuzante pe telefon** (reacții la ars, perfect, timp scăzut) | **nou** | mic | Gheoca |
| 8 | **Confort VR**: vignette la mișcare, snap turn, reglare înălțime | confort | mediu | Sescu |
| 9 | **Performanță Quest 2**: țintă 72 FPS (lumini baked, umbre, particule fum) | confort | mediu | Sescu |
| 10 | **Playtest** pe headset | validare | mic | Fîrțescu |

### Stretch (doar dacă termină devreme)
- VFX: aburi din tigaie, scântei la sear.
- Highscore local și realizări („Zero ars", „Sub 5 minute").
- Un incident amuzant nou (`KitchenIncident`).

### Next sprint (explicit amânat)
- **Crush / NPC**: model, animații (reacție la mâncare), dialog, scor emoțional.
- Rețete noi și dificultate Ușor / Normal / Greu.

## 3. Calendar

| Zi | Plan |
|---|---|
| **Mie 9.12** | Planning 30 min, confirmăm scope-ul, branch-uri, playtest rapid „baseline" (1–2 colegi) |
| **Joi 10.12** | Implementare taskuri 1–9 |
| **Vin 11.12** | Implementare + PR-uri mici, merge zilnic în `main` |
| **Sâm 12.12** | **Feature freeze seara**: merge final, build APK pe Quest 2 |
| **Dum 13.12** | Playtest (task 10), bug fixing, optimizare, README + video scurt |
| **Lun 14.12** | Ultimul test pe device, demo / predare |

```mermaid
gantt
    title Sprint W12 — 9–14 dec
    dateFormat YYYY-MM-DD
    section Pregătire
    Planning + baseline          :a0, 2026-12-09, 1d
    section Implementare
    Taskuri individuale          :a1, 2026-12-10, 3d
    section Integrare
    Merge + build APK            :a2, 2026-12-12, 1d
    Playtest + fix + video       :a3, 2026-12-13, 1d
    Demo                         :milestone, 2026-12-14, 0d
```

## 4. Reguli de lucru

- Un branch per persoană, PR-uri mici, revizuite de cineva din echipă.
- Logica în scripturi și prefab-uri; `SampleScene` editat minim (conflicte).
- Testele existente rămân verzi; teste noi doar unde e logică pură.
- Merge în `main` zilnic. Build-ul de pe Quest 2 se testează **sâmbătă**, nu duminică seara.

## 5. Definition of Done

- [ ] Task-urile 1–9 în `main`, Console fără erori.
- [ ] APK rulează pe Quest 2 la ~72 FPS, 10 minute fără disconfort.
- [ ] Cel puțin 3 persoane termină o rundă fără ajutor.
- [ ] README actualizat + video scurt.

## 6. Pregătire pentru crush (fără să-l implementăm acum)

- Un obiect gol `CrushSpawnPoint` în scenă (poziția ei la masă/ușă).
- Un eveniment `OnMealServed(PlateResult)` pe care NPC-ul îl va asculta.
- Mesajele de pe telefon (task 7) pot fi scrise ca și cum vin de la ea; folosim aceeași sursă de text pe sprintul următor.

## 7. Riscuri

| Risc | Mitigare |
|---|---|
| Doar 5 zile | Scope tăiat; stretch doar la final; feature freeze sâmbătă |
| Build pe Quest ne surprinde | APK testat deja sâmbătă |
| Conflicte de merge | Foldere diferite pe persoană, merge zilnic |
| Playtesteri greu de găsit | Îi programăm azi/mâine |

## 8. Întrebări deschise

1. Ce cere exact cadrul didactic pe 14.12 (demo live, video, document)?
2. Ne ajunge timpul pentru task 3 (comandă vizibilă), sau îl mutăm pe stretch?
