# Duomenų saugojimas ir ištrynimas (REL-03)

> **Juodraštis.** Terminus ir teisinius pagrindus turi patvirtinti teisininkas. Kol jie nepatvirtinti,
> automatinis neaktyvių paskyrų trynimas išjungtas (`Retention__InactiveAccountMonths=0`).

## Ką saugome ir kiek laiko

| Duomenys | Kur | Kiek saugoma | Kaip ištrinama |
|----------|-----|--------------|----------------|
| Paskyra (vardas, el. paštas, slaptažodžio maiša, MFA) | DB `users` | Kol paskyra aktyvi | Vartotojas: Nustatymai → „Ištrinti paskyrą“; neaktyvios – pagal `Retention__InactiveAccountMonths` (išjungta) |
| Namų ūkis, sutartys, pasiūlymų skaičiavimai | DB | Kol yra namų ūkis | Ištrinant `Owner` paskyrą ar namų ūkį – kaskadiškai |
| Įkelti dokumentai (sąskaitos, sutartys) | Privati saugykla (šifruota) | Kol vartotojas jų neištrina | Dokumento, namų ūkio ar paskyros trynimas pašalina ir failą |
| AI ištraukti duomenys | DB | Kaip dokumentas | Kartu su dokumentu |
| Keitimo užklausos, sutikimai | DB | Kaip namų ūkis | Kartu su namų ūkiu; vykdomos užklausos metu namų ūkio ištrinti negalima (409) |
| Sesijų žetonai (maišos) | DB `refresh_tokens` | Pasibaigę / atšaukti – `Retention__SessionTokenDays` (30 d.) | `RetentionWorker` kas 6 val. |
| Slaptažodžio atkūrimo nuorodos (maišos) | DB | Panaudotos / pasibaigusios – `Retention__PasswordResetTokenDays` (7 d.) | `RetentionWorker` |
| Serverio žurnalai | Docker `json-file` | ~200 MB vienam konteineriui (20 MB × 10) | Rotuojami automatiškai |
| Atsarginės kopijos | Serveris + išorinė vieta | `BACKUP_RETENTION_DAYS` (30 d.) | `backup.sh` trina senesnes; išorinėje vietoje – nustatyti tokį patį terminą |

Ištrinti duomenys atsarginėse kopijose lieka iki jų termino pabaigos (iki 30 d.). Atkūrus kopiją, iš naujo
reikia ištrinti per tą laiką pateiktus trynimo prašymus – jie matomi API žurnaluose („Paskyra … ištrinta vartotojo prašymu“).

## Vartotojo teisės (BDAR)

- **Susipažinti / perkelti** (15, 20 str.): Nustatymai → „Atsisiųsti duomenų kopiją“ (`GET /api/account/export`, JSON).
- **Ištrinti** (17 str.): Nustatymai → „Ištrinti paskyrą“ (`DELETE /api/account`, reikia slaptažodžio).
  `Owner` ištrina visą namų ūkį, `Member` – tik save.
- **Ištaisyti** (16 str.): profilio ir sutarčių redagavimas programoje.
- Prašymai el. paštu: atsakyti per 1 mėn.; administratorius gali ištrinti paskyrą tik prisijungęs kaip tas
  vartotojas arba tiesiogiai DB (proceso įrankio administravimo skydelyje dar nėra).

## Kas dar turi būti padaryta prieš paleidimą

- [ ] Teisininkas patvirtina privatumo politiką, sąlygas ir šią lentelę; užpildomi `[...]` laukai.
- [ ] Nuspręsti neaktyvių paskyrų terminą (pvz. 24 mėn.) ir prijungti el. laiškų siuntimą įspėjimui prieš trynimą.
- [ ] Sudaryti duomenų tvarkytojų sąrašą (talpinimas, Anthropic, kopijų saugykla) ir sutartis (DPA).
- [ ] Pakeitus tekstus – padidinti `LegalDocuments.Version` (backend) ir `LEGAL_VERSION` (frontend): vartotojai
      paprašomi sutikti iš naujo.
