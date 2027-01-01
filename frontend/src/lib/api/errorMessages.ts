// Nas tekst po kodu greske sa servera (docs/FRONTEND-INTEGRATION.md, deo 6).
// Poruke sa servera su na engleskom i mogu da se promene, pa se korisniku ne prikazuju.

export const ERROR_MESSAGES: Record<string, string> = {
    // Auth
    INVALID_CREDENTIALS: "Pogrešno korisničko ime ili lozinka.",
    USERNAME_EXISTS: "Korisničko ime je zauzeto.",
    EMAIL_EXISTS: "Nalog sa ovim mejlom već postoji.",
    INVALID_TOKEN: "Link je istekao ili je već iskorišćen.",
    INVALID_REFRESH_TOKEN: "Prijava je istekla, prijavi se ponovo.",
    USER_NOT_FOUND: "Korisnik ne postoji.",
    INVALID_ROLE: "Uloga nije ispravna.",
    CANNOT_CHANGE_OWN_ROLE: "Ne možeš da promeniš svoju ulogu.",
    INVALID_SEARCH: "Unesi bar 3 znaka.",

    // Courses
    COURSE_NOT_FOUND: "Kurs ne postoji.",
    LESSON_NOT_FOUND: "Lekcija ne postoji ili nije objavljena.",
    SECTION_NOT_FOUND: "Ova sekcija više ne postoji. Osveži stranicu.",
    EBOOK_NOT_FOUND: "E-knjiga još nije postavljena.",
    EBOOK_UNAVAILABLE: "E-knjiga trenutno nije dostupna, pokušaj ponovo.",
    NO_EBOOK_ACCESS: "E-knjiga još nije plaćena.",
    NO_COURSE_ACCESS: "Nemaš aktivan upis na ovaj kurs.",
    LESSON_LOCKED: "Lekcija još nije otključana.",
    ACCESS_CHECK_UNAVAILABLE: "Servis trenutno nije dostupan, pokušaj ponovo.",

    // Groups
    INVALID_ENROLLMENT: "Upis nije moguć: grupa je puna ili zatvorena, ili već postoji upis na ovaj kurs.",
    USER_CHECK_UNAVAILABLE: "Servis trenutno nije dostupan, pokušaj ponovo.",
    INVALID_INVITATION: "Poziv nije moguće poslati. Proveri mejl adresu i da li već imaš upis na ovaj kurs.",
    INVITATION_NOT_FOUND: "Poziv ne postoji ili nije za tvoj nalog.",
    CANNOT_ACCEPT_INVITATION: "Na ovaj poziv više ne može da se odgovori, ili već imaš upis na ovaj kurs.",
    CANNOT_DECLINE_INVITATION: "Na ovaj poziv više ne može da se odgovori.",
    INVALID_COURSE_ID: "Kurs ne postoji.",
    CANNOT_CANCEL: "Ovo ne može da se otkaže.",
    CANNOT_FREEZE: "Ovaj upis ne može da se zamrzne.",
    CANNOT_UNFREEZE: "Ovaj upis ne može da se odmrzne.",
    CANNOT_CREATE_GROUP: "Grupa ne može da se napravi. Proveri termine i profesore.",
    CANNOT_ADD_MEMBER: "Polaznik ne može da se doda: grupa je možda popunjena ili je polaznik već upisan na ovaj kurs.",
    CANNOT_MOVE_MEMBER: "Polaznik ne može da se premesti u ovu grupu: možda je puna ili je već počela, ili bi potvrđena grupa ostala bez dovoljno polaznika.",
    CANNOT_ASSIGN: "Termin ne može da se dodeli. Proveri da li profesor u to vreme već ima drugu grupu.",
    CANNOT_START: "Grupa ne može da se pokrene.",
    CANNOT_COMPLETE: "Grupa ne može da se završi.",
    CANNOT_DISSOLVE: "Zatvara se samo prazna grupa koja nije počela.",
    CANNOT_SCHEDULE: "Datum ne može da se postavi: mora biti u budućnosti (najviše godinu dana), a grupa još nije počela.",
    CANNOT_CHANGE_PAYMENT_PLAN: "Grupa je potvrđena; način plaćanja menjaš u delu „Moje uplate”.",
    ENROLLMENT_NOT_FOUND: "Upis nije pronađen.",
    GROUP_NOT_FOUND: "Grupa nije pronađena.",

    // Payments
    ALREADY_OWNED: "Već imaš ovu e-knjigu ili kurs koji je uključuje.",
    INVALID_PAYMENT: "E-knjiga trenutno nije u prodaji.",
    COURSE_PAYMENT_IS_AUTOMATIC: "Uplatnica za kurs stiže sama kad se grupa potvrdi.",
    PRICING_UNAVAILABLE: "Servis trenutno nije dostupan, pokušaj ponovo.",
    NO_PAYMENT_SLIP: "Uplata je već plaćena ili poništena, pa nema uplatnicu.",
    PAYMENT_SLIPS_UNAVAILABLE: "Uplatnice trenutno nisu dostupne. Pokušaj kasnije.",
    PLAN_HAS_PAYMENTS: "Deo je već plaćen, pa način plaćanja više ne može da se promeni. Javi se školi.",
    CANNOT_CHANGE_PLAN: "Način plaćanja više ne može da se menja.",
    CANNOT_REISSUE: "Ova rata ne može ponovo da se izda.",
    INVALID_PROMOTION: "Proveri naziv, procenat i datume.",
    CANNOT_END_PROMOTION: "Akcija je već završena.",
    PROMOTION_NOT_FOUND: "Akcija ne postoji.",
    CANNOT_CONFIRM: "Uplata je već potvrđena.",
    CANNOT_RESOLVE_REVIEW: "Odluka ne može da se sačuva.",
    PAYMENT_NOT_FOUND: "Uplata nije pronađena.",
    PLAN_NOT_FOUND: "Plan plaćanja nije pronađen.",
};

/** Kad kod nije poznat (ili ga nema, npr. 401 i 403 bez tela), gleda se HTTP status. */
export function statusMessage(status: number) {
    switch (status) {
        case 401:
            return "Potrebno je da se prijaviš.";
        case 403:
            return "Nemaš dozvolu za ovu akciju.";
        case 404:
            return "Traženi podatak ne postoji.";
        case 409:
            return "Podaci su se u međuvremenu promenili. Osveži stranicu i pokušaj ponovo.";
        case 429:
            return "Previše pokušaja. Sačekaj malo pa pokušaj ponovo.";
        default:
            return status >= 400 && status < 500
                ? "Proveri unete podatke i pokušaj ponovo."
                : "Došlo je do greške. Pokušaj ponovo.";
    }
}
