# RCsetup

Aplikacja mobilna w .NET 10 i .NET MAUI 10 (MAUI 10.0.130), docelowo tylko Android (API 36).

Status: repozytorium zostało założone. Kod aplikacji nie został jeszcze dodany, a workflow CI nie jest jeszcze skonfigurowany.

## Wymagania (do zweryfikowania na docelowym środowisku)

- .NET SDK 10 (wersja do potwierdzenia przy pierwszym buildzie)
- Obciążenia MAUI (MAUI workloads) zgodne z wersją 10.0.130
- Android SDK z platformą API 36

## Budowanie

Polecenia i ścieżki zostaną uzupełnione po dodaniu kodu aplikacji. Nie są jeszcze zweryfikowane.

## Podpisywanie wydania (signing)

Repozytorium jest publiczne. Nie wolno commitować keystore, haseł ani plików `google-services.json` z danymi konta. Podpisywanie wydań będzie realizowane przez sekrety GitHub Actions (GitHub Secrets). Lista sekretów zostanie opisana, gdy workflow będzie gotowy.

## Licencja

Nieustalona. Decyzja właściciela repozytorium jest w toku. Do czasu wyboru w repozytorium nie ma pliku LICENSE, więc prawa do kodu są zastrzeżone.
