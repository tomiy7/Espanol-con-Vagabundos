import Link from "next/link";
import { LegalList, LegalPage, LegalSection, OWNER } from "../../src/components/LegalPage";

// NACRT: tekst treba da pregleda vlasnik sajta (po mogucstvu i pravnik) pre pustanja.

export const metadata = {
    title: "Uslovi korišćenja",
};

export default function TermsPage() {
    return (
        <LegalPage title="Uslovi korišćenja">
            <p>
                Ovi uslovi važe za korišćenje sajta Español con Vagabundos i za online kurseve španskog jezika
                koje na njemu nudimo. Registracijom ili prijavom na kurs prihvataš ove uslove.
            </p>

            <LegalSection title="1. Ko smo">
                <p>
                    Sajt vodi {OWNER.name}, {OWNER.address}, PIB {OWNER.pib}, matični broj {OWNER.mb}.
                    Kontakt: {OWNER.email}.
                </p>
            </LegalSection>

            <LegalSection title="2. Nalog">
                <LegalList
                    items={[
                        "Za upis na kurs potreban je nalog sa tačnim podacima i potvrđenom email adresom.",
                        "Nalog je lični. Ne deli lozinku ni pristup lekcijama sa drugima.",
                        "Odgovoran/na si za sve što se radi preko tvog naloga. Ako posumnjaš na zloupotrebu, odmah promeni lozinku i javi nam se.",
                        "Možemo privremeno ili trajno zatvoriti nalog koji krši ove uslove.",
                    ]}
                />
            </LegalSection>

            <LegalSection title="3. Kursevi i grupe">
                <LegalList
                    items={[
                        "Kurs se pohađa u grupi, u paru ili individualno, uz lekcije na sajtu i časove sa profesorom.",
                        "Grupa počinje kada se skupi dovoljan broj polaznika i kada profesor odredi datum prvog časa. O potvrdi grupe i datumu obaveštavamo te mejlom.",
                        "Lekcije se otključuju postepeno, tokom trajanja kursa.",
                        "Zadržavamo pravo da promenimo termin ili profesora ako je to neophodno, uz blagovremeno obaveštenje.",
                    ]}
                />
            </LegalSection>

            <LegalSection title="4. Cene i plaćanje">
                <LegalList
                    items={[
                        "Cene su izražene u dinarima (RSD) po osobi i prikazane su na stranici svakog kursa.",
                        "Plaćanje se vrši uplatom na račun, odjednom ili na rate, kako izabereš pri upisu.",
                        "Pristup lekcijama dobijaš kada je uplata evidentirana i grupa aktivna.",
                        "Cene se mogu menjati, ali promena ne važi za kurs na koji si već upisan/a.",
                    ]}
                />
            </LegalSection>

            <LegalSection title="5. Odustajanje i povraćaj novca">
                <p>
                    Ako odustaneš pre početka grupe, vraćamo ceo uplaćeni iznos. Posle početka kursa povraćaj nije
                    moguć za časove koji su već održani. {/* TODO: vlasnik da potvrdi pravila povracaja */}
                    Za odustajanje nam piši na {OWNER.email}.
                </p>
            </LegalSection>

            <LegalSection title="6. Autorska prava">
                <p>
                    Sve lekcije, video snimci, tekstovi, slike i materijali na sajtu su naše autorsko delo ili ih
                    koristimo uz dozvolu. Možeš ih koristiti samo za lično učenje. Nije dozvoljeno kopiranje,
                    deljenje, preprodaja ni javno objavljivanje bez naše pisane saglasnosti.
                </p>
            </LegalSection>

            <LegalSection title="7. Odgovornost">
                <p>
                    Trudimo se da sajt radi bez prekida i da sadržaj bude tačan, ali ne možemo garantovati da
                    nikada neće biti tehničkih problema. Ne odgovaramo za štetu nastalu zbog privremene
                    nedostupnosti sajta ili zbog okolnosti na koje ne možemo da utičemo.
                </p>
            </LegalSection>

            <LegalSection title="8. Lični podaci">
                <p>
                    Kako prikupljamo i čuvamo tvoje podatke, opisano je u{" "}
                    <Link href="/politika-privatnosti" className="font-semibold underline decoration-[#d8c6ff] decoration-2 underline-offset-4">
                        Politici privatnosti
                    </Link>
                    .
                </p>
            </LegalSection>

            <LegalSection title="9. Izmene i merodavno pravo">
                <p>
                    Uslove možemo povremeno menjati; važeća verzija je uvek na ovoj stranici, sa datumom poslednje
                    izmene. Na ove uslove primenjuje se pravo Republike Srbije, a za sporove je nadležan sud prema
                    sedištu vlasnika sajta, osim ako zakon o zaštiti potrošača ne predviđa drugačije.
                </p>
            </LegalSection>
        </LegalPage>
    );
}
