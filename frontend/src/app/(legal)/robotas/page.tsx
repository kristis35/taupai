import type { Metadata } from "next";

export const metadata: Metadata = { title: "SaskaituAgentasBot" };

/** Informacija svetainių administratoriams apie mūsų kainų robotą (User-Agent nuoroda). */
export default function RobotPage() {
  return (
    <>
      <h1>SaskaituAgentasBot</h1>
      <p>
        SaskaituAgentasBot – SąskaitųAgentas.lt programa, kuri gauna paslaugų kainoraščius, kad galėtume palyginti
        elektros, ryšio ir interneto pasiūlymus.
      </p>
      <ul>
        <li>
          Kreipiamės tik į šaltinius, kurie leidžia automatinį duomenų gavimą: oficialias API pagal jų naudojimo
          sąlygas, atviruosius duomenis arba tiekėjų pateiktus kainoraščius pagal susitarimą.
        </li>
        <li>
          Visada laikomės <code>robots.txt</code> taisyklių produktui <code>SaskaituAgentasBot</code>. Jei{" "}
          <code>robots.txt</code> nepasiekiamas, užklausų nesiunčiame.
        </li>
        <li>Užklausas siunčiame retai (dažniausiai kartą per parą) ir tik naujus duomenis (sąlyginės užklausos).</li>
      </ul>
      <p>Jei norite, kad nebesikreiptume, uždrauskite mus robots.txt faile arba parašykite [kontaktinis el. paštas].</p>
    </>
  );
}
