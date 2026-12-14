import type { Metadata } from "next";
import Link from "next/link";

export const metadata: Metadata = { title: "Paslaugų sąlygos" };

/** Paslaugų teikimo sąlygos (JUODRAŠTIS). */
export default function TermsPage() {
  return (
    <>
      <h1>Paslaugų teikimo sąlygos</h1>

      <h2>1. Paslaugos teikėjas</h2>
      <p>[Įmonės pavadinimas], juridinio asmens kodas [kodas], buveinė [adresas], el. paštas [kontaktai].</p>

      <h2>2. Kas yra Paslauga</h2>
      <p>
        SąskaitųAgentas.lt padeda namų ūkiui apskaityti elektros, mobiliojo ryšio, interneto ir kitas sutartis,
        palyginti jas su kitų teikėjų pasiūlymais ir, jūsų įgaliotai, pakeisti teikėją („Sutvarkyk už mane“).
      </p>

      <h2>3. Paskyra</h2>
      <ul>
        <li>Paskyrą gali kurti pilnametis asmuo. Už prisijungimo duomenų saugumą atsakote jūs.</li>
        <li>Pateikiate teisingus duomenis ir įkeliate tik tuos dokumentus, kuriuos turite teisę tvarkyti.</li>
        <li>Paskyrą galite bet kada ištrinti nustatymuose.</li>
      </ul>

      <h2>4. Palyginimai ir dirbtinis intelektas</h2>
      <ul>
        <li>
          Duomenys iš dokumentų ištraukiami automatiškai ir gali būti netikslūs – prieš naudojant juos reikia patikrinti
          ir patvirtinti.
        </li>
        <li>
          Pasiūlymų kainos imamos iš viešų teikėjų šaltinių ir nurodoma, kada patikrintos. Galutinę kainą ir sąlygas
          nustato teikėjas jo sutartyje.
        </li>
        <li>Sutaupymas – skaičiavimas pagal nurodytas prielaidas, o ne garantija.</li>
      </ul>

      <h2>5. Teikėjo keitimas („Sutvarkyk už mane“)</h2>
      <ul>
        <li>
          Keitimą vykdome tik gavę jūsų patvirtintą suvestinę ir atskirus įgaliojimą bei sutikimą perduoti duomenis.
        </li>
        <li>Užklausą galite atšaukti, kol keitimas nepradėtas vykdyti pas teikėjus.</li>
        <li>Naujos sutarties šalys – jūs ir naujasis teikėjas; jo sąlygos taikomos tiesiogiai.</li>
      </ul>

      <h2>6. Kaina</h2>
      <ul>
        <li>Sutarčių apskaita, palyginimai, prenumeratų analizė ir ataskaitos – nemokamai.</li>
        <li>
          Už teikėjo pakeitimą („Sutvarkyk už mane“) mokestis – 10 % nuo patikrinto pirmųjų metų sutaupymo. Sutaupymas
          tikrinamas pagal naujas sąskaitas po pakeitimo; jei sutaupymo nėra, mokesčio nėra. Pavyzdžiui, sutaupius 100 €
          per metus, mokestis – 10 €.
        </li>
        <li>
          Sąskaita išrašoma patikrinus sutaupymą, apmokėti per [14] dienų – internetu per mokėjimų tarpininką arba
          pavedimu. [PVM taikymas, delspinigiai ir ginčų tvarka – bus patikslinta.]
        </li>
      </ul>

      <h2>7. Atsakomybė</h2>
      <p>
        [Atsakomybės ribojimas, force majeure, vartotojų teisės pagal LR civilinį kodeksą ir Vartotojų teisių apsaugos
        įstatymą – parengs teisininkas.]
      </p>

      <h2>8. Asmens duomenys</h2>
      <p>
        Kaip tvarkome duomenis, aprašyta{" "}
        <Link href="/privatumo-politika" className="underline">
          privatumo politikoje
        </Link>
        .
      </p>

      <h2>9. Ginčai ir sąlygų keitimas</h2>
      <p>
        Ginčai sprendžiami derybomis, o nepavykus – Valstybinėje vartotojų teisių apsaugos tarnyboje arba Lietuvos
        Respublikos teismuose. Pakeitus sąlygas, prisijungus paprašysime su jomis sutikti iš naujo.
      </p>
    </>
  );
}
