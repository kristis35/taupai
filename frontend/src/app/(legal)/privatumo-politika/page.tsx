import type { Metadata } from "next";

export const metadata: Metadata = { title: "Privatumo politika" };

/**
 * Privatumo politika (JUODRAŠTIS). Saugojimo terminai turi atitikti `docs/duomenu-saugojimas.md` ir
 * backend'o `Retention` nustatymus.
 */
export default function PrivacyPolicyPage() {
  return (
    <>
      <h1>Privatumo politika</h1>
      <p>
        Ši politika paaiškina, kokius asmens duomenis tvarko SąskaitųAgentas.lt (toliau – <em>Paslauga</em>), kodėl,
        kiek laiko juos saugome ir kokias teises turite.
      </p>

      <h2>1. Duomenų valdytojas</h2>
      <p>
        [Įmonės pavadinimas], juridinio asmens kodas [kodas], buveinė [adresas], el. paštas [privatumo kontaktai]. Su
        duomenų apsauga susijusiais klausimais rašykite [el. paštas].
      </p>

      <h2>2. Kokius duomenis tvarkome</h2>
      <ul>
        <li>
          Paskyros duomenys: vardas, pavardė, el. pašto adresas, slaptažodžio maiša (paties slaptažodžio nesaugome).
        </li>
        <li>Namų ūkio duomenys: pavadinimas, miestas, gyventojų skaičius.</li>
        <li>
          Sutarčių duomenys: paslaugų teikėjai, planai, kainos, sutarčių numeriai ir terminai, kuriuos įvedate arba
          patvirtinate.
        </li>
        <li>
          Įkelti dokumentai (sąskaitos, sutartys) ir iš jų automatiškai ištraukti duomenys: teikėjas, planas, kainos,
          suvartojimas, sutarties datos, kliento ar sutarties numeriai.
        </li>
        <li>
          Teikėjo keitimo užklausos: patvirtinta suvestinė, kontaktinis telefonas, jūsų suteikti įgaliojimai ir
          sutikimai (su data, IP adresu ir naršykle – kaip sutikimo įrodymas).
        </li>
        <li>
          Namų ūkio nariai: kviečiamo asmens el. paštas ir vaidmuo. Pakviesti nariai mato bendrus namų ūkio duomenis
          (sutartis, dokumentus, sutaupymus, ataskaitas).
        </li>
        <li>
          Mokėjimų duomenys: išrašytos sąskaitos, sumos, apmokėjimo būsena ir būdas. Banko kortelės ar banko
          prisijungimo duomenų negauname – juos tvarko mokėjimų tarpininkas.
        </li>
        <li>Saugumo duomenys: prisijungimo laikas, IP adresas, nesėkmingi bandymai, užklausų žurnalai.</li>
      </ul>

      <h2>3. Tikslai ir teisiniai pagrindai</h2>
      <table>
        <thead>
          <tr>
            <th>Tikslas</th>
            <th>Pagrindas (BDAR 6 str.)</th>
          </tr>
        </thead>
        <tbody>
          <tr>
            <td>Paskyros sukūrimas, sutarčių apskaita, pigesnių pasiūlymų paieška</td>
            <td>Sutarties vykdymas (b p.)</td>
          </tr>
          <tr>
            <td>Teikėjo keitimas jūsų vardu („Sutvarkyk už mane“)</td>
            <td>Sutarties vykdymas ir jūsų atskiras įgaliojimas bei sutikimas perduoti duomenis teikėjams (a, b p.)</td>
          </tr>
          <tr>
            <td>Duomenų ištraukimas iš dokumentų dirbtiniu intelektu</td>
            <td>Sutarties vykdymas (b p.); rezultatą visada galite patikrinti ir pataisyti</td>
          </tr>
          <tr>
            <td>Paslaugos saugumas, piktnaudžiavimo prevencija, žurnalai</td>
            <td>Teisėtas interesas (f p.)</td>
          </tr>
          <tr>
            <td>Sąskaitų už paslaugą išrašymas, apmokėjimas ir apskaita</td>
            <td>Sutarties vykdymas (b p.) ir teisinė prievolė saugoti apskaitos dokumentus (c p.)</td>
          </tr>
        </tbody>
      </table>

      <h2>4. Kam perduodame duomenis</h2>
      <ul>
        <li>
          <strong>Anthropic PBC</strong> (JAV) – Claude API, kuriuo ištraukiame duomenis iš įkeltų dokumentų. Dokumento
          tekstas ar failas perduodamas tik apdorojimui. [Perdavimo pagrindas: ES–JAV duomenų apsaugos sistema /
          standartinės sutarčių sąlygos; duomenų tvarkymo sutartis – patikslinti.]
        </li>
        <li>
          Elektros, ryšio ir interneto teikėjai – tik pateikus keitimo užklausą ir tik jai įvykdyti reikalingi duomenys.
        </li>
        <li>
          <strong>Paysera LT, UAB</strong> (Lietuva) – mokėjimų tarpininkas, jei sąskaitą apmokate internetu: sąskaitos
          numeris, suma ir el. paštas.
        </li>
        <li>[Prieglobos (serverių) paslaugų teikėjas, šalis] – duomenų bazė, dokumentai ir atsarginės kopijos.</li>
      </ul>
      <p>Duomenų neparduodame ir nenaudojame reklamai.</p>

      <h2>5. Kiek laiko saugome</h2>
      <table>
        <thead>
          <tr>
            <th>Duomenys</th>
            <th>Terminas</th>
          </tr>
        </thead>
        <tbody>
          <tr>
            <td>Paskyra, namų ūkis, sutartys, dokumentai ir ištraukti duomenys</td>
            <td>Kol naudojatės paskyra. Ištrynus paskyrą – ištrinami iš karto (dokumentų failai taip pat).</td>
          </tr>
          <tr>
            <td>Keitimo užklausos, įgaliojimai ir sutikimai</td>
            <td>
              Kol naudojatės paskyra. [Ar sutikimų įrodymus reikia saugoti ilgiau po paskyros ištrynimo – sprendžia
              teisininkas.]
            </td>
          </tr>
          <tr>
            <td>Išrašytos sąskaitos ir mokėjimų įrašai</td>
            <td>
              [10 metų] – kaip reikalauja apskaitos įstatymai; ištrynus paskyrą lieka tik sąskaitos (be sutarčių ir
              dokumentų).
            </td>
          </tr>
          <tr>
            <td>Pasibaigę prisijungimo seansai</td>
            <td>30 dienų po pabaigos</td>
          </tr>
          <tr>
            <td>Slaptažodžio atkūrimo nuorodos</td>
            <td>7 dienos po panaudojimo ar pabaigos</td>
          </tr>
          <tr>
            <td>Serverio žurnalai</td>
            <td>[30 dienų]</td>
          </tr>
          <tr>
            <td>Atsarginės duomenų bazės kopijos</td>
            <td>[30 dienų] – ištrinti duomenys iš kopijų dingsta per šį laikotarpį</td>
          </tr>
          <tr>
            <td>Neaktyvios paskyros</td>
            <td>[Terminas neaktyvioms paskyroms ir įspėjimas prieš ištrinant – bus nustatytas]</td>
          </tr>
        </tbody>
      </table>

      <h2>6. Jūsų teisės</h2>
      <ul>
        <li>
          Gauti savo duomenų kopiją ir perkelti duomenis –{" "}
          <em>Nustatymai → Jūsų duomenys → Atsisiųsti duomenų kopiją</em>.
        </li>
        <li>Ištaisyti duomenis – sutartis ir profilį galite redaguoti patys.</li>
        <li>
          Ištrinti duomenis – <em>Nustatymai → Jūsų duomenys → Ištrinti paskyrą</em> arba ištrinant atskirus dokumentus.
        </li>
        <li>Atšaukti sutikimą ar įgaliojimą – atšaukiant keitimo užklausą, kol ji nepradėta vykdyti.</li>
        <li>Nesutikti su tvarkymu teisėto intereso pagrindu, apriboti tvarkymą – parašykite [el. paštas].</li>
        <li>
          Pateikti skundą Valstybinei duomenų apsaugos inspekcijai (
          <a href="https://vdai.lrv.lt" className="underline">
            vdai.lrv.lt
          </a>
          ).
        </li>
      </ul>

      <h2>7. Saugumas</h2>
      <p>
        Duomenys perduodami tik šifruotu ryšiu (HTTPS). Dokumentai saugomi šifruoti, privačioje saugykloje, tikrinami
        antivirusine programa; prie jų prieina tik jūsų namų ūkio nariai ir, kai reikia jūsų užklausai, administratoriai
        (kiekviena prieiga registruojama). Administratoriai jungiasi su dviejų veiksnių autentifikacija. Dviejų veiksnių
        autentifikaciją galite įjungti ir savo paskyrai.
      </p>

      <h2>8. Slapukai</h2>
      <p>
        Naudojame tik būtinus prisijungimo slapukus (<code>sa_access</code>, <code>sa_refresh</code>,{" "}
        <code>sa_mfa</code>). Analitikos ir reklamos slapukų nenaudojame, todėl sutikimo jiems neklausiame.
      </p>

      <h2>9. Pakeitimai</h2>
      <p>Iš esmės pakeitus politiką, prisijungus paprašysime su ja susipažinti iš naujo.</p>
    </>
  );
}
