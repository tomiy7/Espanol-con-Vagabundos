# Napredak na serveru, završetak kursa i zamrznuti učenici

Celina 3 od 5. **Status: urađeno po ovlašćenju, odluke označene sa ❓ čekaju potvrdu.**

## Zašto
Napredak se sada čuva samo u pregledaču: nestaje na drugom uređaju, a škola ne zna da li je kurs završen. Groups već ume da
primi poruku `CourseCompleted`, ali je niko ne šalje.

## Odluke
| Pitanje | Odluka | Ako nije dobra |
|---|---|---|
| ❓ Kada je kurs završen | Sve sekcije svih objavljenih lekcija su označene **i** prošla je poslednja nedelja kursa (`duration_weeks`) | Menja se jedan uslov (`CourseProgress.IsCourseCompleted`) |
| ❓ Kurs bez trajanja | Ne završava se sam, osoblje zatvara grupu kao i do sada | |
| ❓ Zamrznut učenik | Vidi lekcije koje su mu već otvorene i može da ih označava; nove se ne otvaraju | Jedan uslov u `Enrollment.GrantsAccess` |
| ❓ Grupa se završi dok je učenik zamrznut | Posle odmrzavanja nastavlja sam: lekcije se otvaraju istim tempom | Premeštanje u drugu grupu ostaje dogovor |
| ❓ Istek zamrzavanja (30 dana) | Ništa automatski; osoblje vidi spisak zamrznutih sa oznakom isteka | |

Uslov „prošla poslednja nedelja“ postoji jer se sadržaj često dodaje usput: bez njega bi učenik koji pređe prve tri objavljene lekcije
„završio“ kurs, a to se ne može vratiti i pokreće rok od 30 dana za pristup.

## Pristupi koji su razmotreni
1. **Napredak u Courses-u, posebna šema `progress` u istoj bazi (izabrano).** Courses zna lekcije i sekcije, a Directus vidi samo `public`.
2. Napredak u Groups-u: morao bi da zna sadržaj kursa.
3. Tabele u Directus-u: administracija bi mogla da menja napredak, a šemu bi vodila dva alata.

## Rute (Courses)
- `GET /progress/courses/{courseId}` → `{ courseId, completedSectionIds, lessons: [{ lessonId, totalSections, completedSections }],
  totalSections, completedSections, percentage, completedAt }`. Osoblje dobija prazan napredak.
- `POST` i `DELETE /progress/sections/{sectionId}/complete` → `204`, ponavljanje nije greška. `403 LESSON_LOCKED` za zaključanu
  lekciju, `403 NO_COURSE_ACCESS` bez upisa, `404 SECTION_NOT_FOUND`.
- `percentage` je 100 samo kad je sve označeno.

Napredak se vodi po upisu: ko otkaže i upiše se ponovo, kreće od nule. Sekcija koja se obriše ili sakrije ne računa se.

## Završetak
Provera ide pri označavanju i pri čitanju napretka (učenik može sve da označi pre kraja poslednje nedelje). Zapis o završetku i poruka
`CourseCompleted` snimaju se zajedno, jednom po upisu. Skidanje oznake posle toga ne vraća kurs u nezavršen.

## Groups
- `GET /enrollments/access` dobija `status` (`Active`, `Frozen`, `Completed`) i `courseWeek` (1 = prva nedelja, zamrzavanje se ne računa).
- `GET /enrollments/frozen` [profesor, admin] → `[{ enrollmentId, userId, fullName, courseId, groupId, groupStatus, frozenAt, daysFrozen, expired }]`.

## Baza
Nova šema `progress` u bazi `coursesdb`: `section_completions`, `course_completions`, `outbox_messages`. Tabele Directus-a se ne diraju.

## Van obima
Ocenjivanje zadataka i završni test (nema ruta za odgovore), pregled napretka učenika za profesora, prenos napretka iz pregledača.
