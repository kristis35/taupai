# Kainoraščių šaltiniai (NEXT-04)

Kainos į pasiūlymų katalogą gali būti gaunamos automatiškai, bet **tik iš šaltinių, kurie tai leidžia**. Tiekėjų
svetainių kopijavimas (scraping) nenaudojamas.

## Leidžiami šaltiniai

| Tipas | Leidimo pagrindas | Pavyzdys |
|---|---|---|
| `EntsoeDayAhead` | Oficiali API su naudojimo sąlygomis | ENTSO-E Transparency Platform – Lietuvos (Nord Pool LT) biržos elektros kainos |
| `JsonFeed` / `CsvFeed` | Susitarimas su tiekėju arba atvirieji duomenys | Tiekėjo pateiktas kainoraščio failas ar API |

Kiekvienam šaltiniui administratorius privalo nurodyti leidimo pagrindą ir pastabą (pvz. sutarties numerį ar
naudojimo sąlygų nuorodą). Be jos šaltinio išsaugoti negalima.

Patikrinta ir atmesta: Elering API (`dashboard.elering.ee`) – jo `robots.txt` draudžia automatinį naudojimą
(`Disallow: /`).

## Kaip vyksta gavimas

1. Foninis procesas (`PriceSources:WorkerEnabled`) kas valandą paleidžia šaltinius, kurių intervalas praėjo.
   Administratorius gali paleisti ir rankiniu būdu („Tikrinti dabar“).
2. Prieš kiekvieną užklausą tikrinamas `robots.txt` (RFC 9309) mūsų User-Agent produktui `SaskaituAgentasBot`.
   Jei draudžiama arba `robots.txt` nepasiekiamas (5xx, tinklo klaida) – užklausa nesiunčiama, būsena „Draudžia
   robots.txt“. 4xx atsakymas (failo nėra) reiškia, kad leidžiama.
3. Užklausos: tik `https`, identifikuojantis User-Agent (`PriceSources:UserAgent`), sąlyginės užklausos
   (`If-None-Match` / `If-Modified-Since`), atsakymo dydžio riba (`PriceSources:MaxResponseBytes`).
4. Pasikeitusios kainos tampa **pasiūlymais**. Administratorius juos patvirtina arba atmeta
   (Administravimas → Kainų šaltiniai). Patvirtinus kataloge sukuriama nauja kainos versija nuo nurodytos datos.
   Jei šaltiniui įjungtas „Taikyti kainas automatiškai“, pasiūlymai pritaikomi iš karto.

## ENTSO-E (biržos elektros kainos)

- Adresas: `https://web-api.tp.entsoe.eu/api`, dokumento tipas A44 (day-ahead), zona `10YLT-1001A0008Q`.
- Raktas: nemokamas. Užsiregistruokite transparency.entsoe.eu ir parašykite transparency@entsoe.eu su prašymu
  „Restful API access“. Raktas nurodomas tik serverio nustatyme `PriceSources__EntsoeSecurityToken`
  (produkcijoje `ENTSOE_SECURITY_TOKEN`); jis nesaugomas DB ir nerašomas į žurnalus.
- Gaunami paskutinių 3 mėnesių duomenys, skaičiuojami mėnesio vidurkiai (€/MWh).
- Biržos planams (planas su „Biržos kaina“ ir nurodytu priedu `ExchangeAddOnPerKwh`) siūloma kWh kaina:
  `vidurkis / 1000 × (1 + PVM) + priedas`, pagal paskutinį pilną mėnesį. Tai įvertis – faktinė kaina priklausys
  nuo to mėnesio biržos.

## Tiekėjo srauto formatas

JSON (šaknyje masyvas arba objektas su `plans`):

```json
{
  "plans": [
    {
      "id": "tiekejo-plano-id",
      "name": "Plano pavadinimas",
      "validFrom": "2027-01-01",
      "validTo": null,
      "monthlyFee": 12.99,
      "energyPricePerKwh": null,
      "discountedMonthlyFee": 9.99,
      "discountMonths": 6,
      "oneTimeFee": 0,
      "url": "https://tiekejas.lt/planai/plano-id"
    }
  ]
}
```

CSV – tie patys stulpeliai, pirmoji eilutė – antraštė, skirtukas `,` arba `;`, dešimtainis taškas.
Privalomas stulpelis `monthlyFee`.

Planai susiejami pagal `id` su plano išoriniu ID (`ServicePlan.ExternalId`), o jei jo nėra – pagal tiekėją ir
pavadinimą. Nerasti planai rodomi paleidimo įspėjimuose. Kainos – su PVM, eurais. Iš vieno srauto priimama iki 2000
eilučių.
