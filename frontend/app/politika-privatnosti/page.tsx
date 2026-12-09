import Link from "next/link";
import { LegalList, LegalPage, LegalSection, OWNER } from "../../src/components/LegalPage";

// NACRT po Zakonu o zastiti podataka o licnosti (ZZPL); vlasnik sajta treba da ga pregleda pre pustanja.

export const metadata = {
    title: "Politika privatnosti",
};

export default function PrivacyPage() {
    return (
        <LegalPage title="Politika privatnosti">
            <p>
                Ovde objašnjavamo koje lične podatke prikupljamo, zašto, koliko dugo ih čuvamo i koja su tvoja
                prava, u skladu sa Zakonom o zaštiti podataka o ličnosti Republike Srbije.
            </p>

            <LegalSection title="1. Rukovalac podacima">
                <p>
                    {OWNER.name}, {OWNER.address}, PIB {OWNER.pib}. Za sva pitanja o podacima piši na {OWNER.email}.
                </p>
            </LegalSection>

            <LegalSection title="2. Koje podatke prikupljamo">
                <LegalList
                    items={[
                        <><strong>Pri registraciji:</strong> ime, prezime, korisničko ime, email adresa, broj telefona, pol i lozinka (čuvamo je samo u šifrovanom obliku).</>,
                        <><strong>Tokom kursa:</strong> kurs i grupa na koje si upisan/a, izabrani način plaćanja, evidencija uplata i napredak kroz lekcije.</>,
                        <><strong>Preko kontakt forme:</strong> ime, email adresa i sadržaj poruke.</>,
                    ]}
                />
                <p>Ne prikupljamo podatke o platnim karticama: plaćanje se vrši uplatom na račun.</p>
            </LegalSection>

            <LegalSection title="3. Zašto ih koristimo">
                <LegalList
                    items={[
                        "da bismo otvorili i vodili tvoj nalog i omogućili ti pristup kursu (izvršenje ugovora);",
                        "da bismo te rasporedili u grupu, a profesor mogao da te kontaktira u vezi sa časovima (telefon vidi samo tvoj profesor i administrator);",
                        "da bismo ti slali obaveštenja vezana za nalog i kurs: potvrdu email adrese, promenu lozinke, potvrdu grupe i datum prvog časa;",
                        "da bismo evidentirali uplate, kako nalažu propisi o računovodstvu;",
                        "da bismo odgovorili na tvoju poruku.",
                    ]}
                />
                <p>Ne šaljemo reklamne poruke i ne prodajemo podatke nikome.</p>
            </LegalSection>

            <LegalSection title="4. Ko još ima pristup">
                <p>Podatke obrađuju samo pružaoci usluga koji su nam neophodni za rad sajta:</p>
                <LegalList
                    items={[
                        "pružalac hostinga na čijim se serverima nalazi sajt i baza podataka;", // TODO: navesti hosting kad bude izabran
                        "servis za slanje email poruka;",
                        "Resend (resend.com), za prosleđivanje poruka iz kontakt forme;",
                        "YouTube, kada pustiš video u lekciji (tada važe i Google-ova pravila privatnosti).",
                    ]}
                />
            </LegalSection>

            <LegalSection title="5. Koliko dugo čuvamo podatke">
                <LegalList
                    items={[
                        "podatke naloga, dok nalog postoji, a najduže godinu dana od poslednjeg kursa, osim ako ranije zatražiš brisanje;",
                        "evidenciju uplata, onoliko koliko propisuju računovodstveni propisi;",
                        "poruke iz kontakt forme, dok je potrebno da odgovorimo na upit.",
                    ]}
                />
            </LegalSection>

            <LegalSection title="6. Lokalno skladište pretraživača">
                <p>
                    Ne koristimo kolačiće za praćenje ni reklame. U lokalnom skladištu tvog pretraživača
                    (localStorage) čuvamo samo podatke potrebne za rad sajta: oznaku prijave na nalog i napredak
                    kroz lekcije. Oni se brišu odjavom ili brisanjem podataka pretraživača.
                </p>
            </LegalSection>

            <LegalSection title="7. Tvoja prava">
                <p>U svakom trenutku možeš zatražiti:</p>
                <LegalList
                    items={[
                        "uvid u podatke koje imamo o tebi i njihovu kopiju;",
                        "ispravku netačnih podataka;",
                        "brisanje podataka i naloga (osim onih koje po zakonu moramo da čuvamo);",
                        "ograničenje obrade ili prenos podataka drugom rukovaocu.",
                    ]}
                />
                <p>
                    Zahtev pošalji na {OWNER.email}; odgovaramo najkasnije u roku od 30 dana. Ako smatraš da su ti
                    prava povređena, možeš podneti pritužbu Povereniku za informacije od javnog značaja i zaštitu
                    podataka o ličnosti (poverenik.rs).
                </p>
            </LegalSection>

            <LegalSection title="8. Bezbednost">
                <p>
                    Lozinke čuvamo samo u šifrovanom obliku, veza sa sajtom je zaštićena (HTTPS), a pristup podacima
                    polaznika imaju samo njihov profesor i administrator.
                </p>
            </LegalSection>

            <LegalSection title="9. Izmene">
                <p>
                    O važnijim izmenama ove politike obavestićemo te mejlom. Pogledaj i{" "}
                    <Link href="/uslovi-koriscenja" className="font-semibold underline decoration-[#d8c6ff] decoration-2 underline-offset-4">
                        Uslove korišćenja
                    </Link>
                    .
                </p>
            </LegalSection>
        </LegalPage>
    );
}
