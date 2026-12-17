# RCsetup • Garaż

Aplikacja do zapisywania i porównywania konfiguracji podwozi RC drift. Android API 36, .NET 10, .NET MAUI 10.0.130. Interfejs po polsku, dane offline.

## Jak korzystać

1. W garażu wybierz **Uniwersalne RC Drift** dla dowolnego modelu. RDX oraz MC-III nadal są dostępne jako osobne szablony. Zobacz [zasady wspólnej karty](docs/universal-setup.md).
2. Wybierz „Nowa konfiguracja”, podaj nazwę i uzupełnij wybrane pola. Zmiana sekcji zachowuje szkic. Wrócenie bez zapisu odrzuca zmiany.
3. Po zapisaniu użyj „Utwórz kopię”, zmień wybrane nastawy i zapisz pod nową nazwą.
4. Wybierz „Porównaj konfiguracje”. Możesz zestawić RDX z MC-III. Najpierw widać zmiany, dalej pozostałe wspólne pola i osobno pozycje tylko jednego modelu. Przy tym samym podwoziu wyświetlane są wyłącznie różnice. Strzałka prowadzi od pierwszej konfiguracji do drugiej. Kreska oznacza brak wartości. Porównanie pomija nazwę i czas utworzenia.

## Przegląd kodu i architektura

Punktem wyjścia jest commit `2e47de2`. Zawierał już modele, repozytorium SQLite, kalkulator, mechanizm porównywania i dwa szablony JSON. Brakowało ich połączenia z ekranem głównym. Odczyt listy wymagał dodatkowego zapytania dla każdego wpisu.

- **Interfejs** — App otwiera NavigationPage. MainPage odpowiada za garaż, ComparisonPage za porównanie. EditPage generuje pola bieżącej sekcji i trzyma szkic do zatwierdzenia. Ui zawiera wspólne style i kontrolki MAUI. Kod C# bez dodatkowego frameworka MVVM.
- **Logic** — Chassis.Load odczytuje osadzone pliki JSON, TemplateJson uruchamia walidację, SetupForm normalizuje liczby i przygotowuje FDR, SetupComparer wskazuje różne wartości według identyfikatorów. Dodając podwozie, umieść JSON w Resources/Raw/templates z unikalnym `id` i opcjonalną nazwą `name`, po czym przebuduj aplikację. Chassis.Discover wykrywa osadzone pliki. To samo ID pola musi oznaczać tę samą wielkość i jednostkę.
- **Domain** — Setup identyfikuje szablon i jego wersję. ChassisTemplate oraz FieldDefinition opisują pola. Zmiana wersji blokuje edycję starszych wpisów do czasu opracowania migracji danych szablonu.
- **Data** — MauiProgram rejestruje SetupRepository jako singleton. Repozytorium otwiera połączenie na czas operacji. Interfejs zleca operacje SQLite poza głównym wątkiem. Lista korzysta z jednego zapytania. System.Text.Json korzysta z generowanych metadanych.
- **Testy** — osobny projekt net10.0 kompiluje te same pliki Domain, Logic i Data, bez emulatora. Istniejący workflow CI wykrywa projekt po Microsoft.NET.Test.Sdk.

## Baza danych

Plik `rcsetup.db` w FileSystem.AppDataDirectory. Tabela `Setups` ma kolumny wymagane przy zapisie.

| Kolumna | Typ | Znaczenie |
|---|---|---|
| Id | TEXT PRIMARY KEY | GUID konfiguracji, nowy dla każdej kopii |
| TemplateId | TEXT | Identyfikator podwozia z JSON |
| TemplateVersion | INTEGER | Wersja przy zapisie |
| ValuesJson | TEXT | Słownik identyfikatorów i wartości tekstowych |
| CreatedAt | TEXT | Czas utworzenia ISO 8601, nowe wpisy w UTC |
| Name | TEXT | Nazwa, dla starszych rekordów domyślnie pusty tekst |

Przy otwarciu repozytorium sprawdza obecność kolumny Name i dodaje ją w razie potrzeby. Starsze wpisy są wyświetlane z datą. Indeks IX_Setups_Template obejmuje TemplateId i CreatedAt. FDR jest wyliczane na bieżąco. Opcjonalne pola nie wymagają osobnych kolumn. Brak synchronizacji i eksportu. Usunięcie danych aplikacji może spowodować utratę konfiguracji.

## Ograniczenia i weryfikacja

RDX ma rozszerzony szablon roboczy oparty na wspólnych polach MC-III. Zgodność z kartą producenta wymaga sprawdzenia. Wersja 1 pozostaje zgodna z zapisami czteropolowymi. Seryjne przełożenie wewnętrzne RDX wynosi 2,600 według [tabeli Rêve D](https://teamreved.com/wp-content/uploads/2023/01/RDX_Gear.pdf). MC-III domyślnie używa tego samego przełożenia zgodnie z potwierdzeniem właściciela projektu. W obu szablonach można wpisać własne przełożenie dla zmodyfikowanego napędu. Nazwy części i opcje wyboru zachowują brzmienie szablonu. Pola bez granic w JSON nie mają kontroli zakresów mechanicznych. Lista garażu ładuje wszystkie wpisy wybranego modelu.

Przeprowadzono niezależną kontrolę JSON i XML oraz wykonano zapytania SQL z repozytorium w SQLite. Workflow CI wykonuje testy xUnit i buduje APK oraz AAB. Podpisywanie wydania i działanie na urządzeniu wymagają osobnej weryfikacji.

```bash
dotnet test tests/RCsetup.Tests/RCsetup.Tests.csproj -c Release
```

Próba na telefonie powinna objąć zapis RDX i MC-III z kołem głównym 80 zębów i zębatką silnika 20 zębów (FDR 10,4 bez ostrzeżenia), kopię z przełożeniem 2,5 (FDR 10), porównanie jednego zmienionego pola, restart i usunięcie kopii. Dla MC-III sprawdź zachowanie notatki po zmianie sekcji, wpisanie ujemnego kąta oraz odrzucenie ułamkowej liczby zębów.

## Wymagania (do zweryfikowania na docelowym środowisku)

- .NET SDK 10 (wersja do potwierdzenia przy pierwszym buildzie)
- Obciążenia MAUI (MAUI workloads) zgodne z wersją 10.0.130
- Android SDK z platformą API 36

## Budowanie

```
dotnet workload install maui-android
dotnet publish src/RCsetup/RCsetup.csproj -f net10.0-android36.0 -c Release -p:AndroidPackageFormat=apk
```
Wyniki kompilacji są dostępne w zakładce Actions.

## Podpisywanie wydania (signing)

Repozytorium jest publiczne. Nie wolno commitować keystore, haseł ani plików `google-services.json` z danymi konta. Podpisywanie wydań będzie realizowane przez sekrety GitHub Actions (GitHub Secrets). Lista sekretów zostanie opisana, gdy workflow będzie gotowy.

## Licencja

MIT (plik `LICENSE`, właściciel praw wpisany jako `olimek`, do potwierdzenia).
