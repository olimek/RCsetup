# RCsetup

Aplikacja mobilna w .NET 10 i .NET MAUI 10 (MAUI 10.0.130), docelowo tylko Android (API 36).

Status: szkielet projektu Android (MAUI, pusta strona bez funkcji) i workflow CI (`.github/workflows/ci.yml`). Lokalnie zweryfikowano tylko `dotnet restore`. Build i podpisywanie nie są zweryfikowane do czasu zielonego przebiegu CI.

## Wymagania (do zweryfikowania na docelowym środowisku)

- .NET SDK 10 (wersja do potwierdzenia przy pierwszym buildzie)
- Obciążenia MAUI (MAUI workloads) zgodne z wersją 10.0.130
- Android SDK z platformą API 36

## Budowanie

```
dotnet workload install maui-android
dotnet publish src/RCsetup/RCsetup.csproj -f net10.0-android36.0 -c Release -p:AndroidPackageFormat=apk
```
Nie zweryfikowano lokalnie (brak Android SDK w kontenerze). Sprawdź wynik w zakładce Actions.

## Podpisywanie wydania (signing)

Repozytorium jest publiczne. Nie wolno commitować keystore, haseł ani plików `google-services.json` z danymi konta. Podpisywanie wydań będzie realizowane przez sekrety GitHub Actions (GitHub Secrets). Lista sekretów zostanie opisana, gdy workflow będzie gotowy.

## Licencja

MIT (plik `LICENSE`, właściciel praw wpisany jako `olimek`, do potwierdzenia).
