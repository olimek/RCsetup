# Wspólna karta RC Drift 1:10

Pierwszy etap: wspólny formularz manualny, niezależny od producenta. Zapisz osobno ustawienia dla różnych modeli, wpisując model w sekcji Ogólne. Porównuj zapisane konfiguracje w tym samym formularzu. Szablony RDX i MC-III oraz ich dotychczasowe zapisy pozostają dostępne. Nie ma migracji ani automatycznego przepisywania dotychczasowych kątów.

| Dane | Zakres | Zapis |
| --- | --- | --- |
| Camber | Przód / tył | Stopnie. Ujemny, gdy góra koła jest pochylona do wewnątrz. |
| Toe | Przód / tył | Stopnie na koło (nie łącznie dla osi). Zbieżność dodatnia, rozbieżność ujemna. |
| Caster | Przód | Stopnie. Dodatni, gdy górna część osi skrętu jest cofnięta. |
| Sztywność sprężyn | Przód / tył | Wpisz N/mm, jeśli znasz. W przeciwnym razie zachowaj producenta i oznaczenie sprężyny. |
| Olej w amortyzatorze | Przód / tył | Wpisz jednostkę i wartość producenta (np. cSt, WT lub oznaczenie katalogowe). Nie przeliczaj WT na cSt bez tabeli konkretnej marki. |
| Brak danych | Wszystkie pola | Pozostaw puste. Zero to wpisana wartość, nie brak pomiaru. |

Karta zapisuje jedną bazową wartość geometrii na oś. Nie podstawia pomiaru z jednego koła za obie strony. Nowe klucze zbieżności są odrębne od starych: nie wiemy, czy istniejące zapisy odnoszą się do koła, czy do osi. Producent/model, miejsce, nawierzchnia, opony i notatki są opcjonalne. Pola specyficzne dla konstrukcji i eksport producenta nie definiują wspólnego formatu.

## Próbka rynku, nie ranking

- [Yokomo MD1.0, karta producenta](https://www.teamyokomo.com/cdn/shop/files/MD1.0_Blank_Setup_sheet.pdf?v=4026230623975546197): formularz zawiera parametry platformy, których nie trzeba przenosić do wspólnej karty.
- [MST RMX 3.0 KMV, karta RWD](https://www.rc-mst.com/_upload/down_item_img/202110200351532a.pdf#page=11) i [MST MRX GT V1.5, karta AWD](https://www.rc-mst.com/_upload/down_item_img/202311070842072a.pdf#page=12): oba typy napędu mają geometrię i ustawienia amortyzatorów, ale producent stosuje własne oznaczenia oleju i sprężyn.
- [Team Associated DC10, karta producenta](https://img2.associatedelectrics.com/pdf/cars_and_trucks/DC10_Drift_Car/Kit/DC10_Editable_Setup_Sheet_BLANK_9-5-2024.pdf#page=1): olej i sprężyny osobno dla przodu i tyłu; tłoczki i skok zapisano osobno.
- [Rêve D RDX, dokumentacja](https://teamreved.com/product/rkd-rdxa): fabrycznie ustalona geometria nie wyklucza zapisu pomiaru, ale nie wymusza, by pole było wypełnione.

## Następny etap: pomiar telefonem

Najpierw camber. Skalibruj uchwyt na płaszczyźnie odniesienia, odczytuj nachylenie z akcelerometru na postoju i wykorzystaj żyroskop do wykrywania ruchu. Zapisz osobno stan każdego koła, ręczny zapis zostaw jako alternatywę. Porównaj powtarzalność z fizycznym kątomierzem przy kilku znanych kątach przed deklarowaniem dokładności. Toe potrzebuje mechanicznego odniesienia do osi podwozia: grawitacja nie wskazuje kierunku w poziomie, a całkowanie żyroskopu dryfuje. Caster wymaga dalszej walidacji przyrządu lub procedury skrętu. [Dokumentacja czujników Androida](https://developer.android.com/develop/sensors-and-location/sensors/sensors_motion?hl=en).

Eksport PDF to późniejszy, osobny etap: mapowanie wspólnego rekordu do karty producenta.

## Najbliższe kroki

1. **Sprawdzenie wydania Android.** Przygotuj wyłącznie podpisany APK; AAB nie jest potrzebny. Nie udostępniaj APK z bieżącego workflow jako wydania, bo jego artefakty są unsigned. Podpisz APK lokalnie albo zmień workflow osobno dopiero po bezpiecznym skonfigurowaniu podpisu poza repozytorium.
2. **Test instalacji i danych.** Na telefonie zapisz po jedną konfigurację dla dwóch różnych podwozi, zamknij aplikację całkowicie, otwórz ponownie i porównaj zapisy. Sprawdź również starsze rekordy RDX i MC-III oraz brak danych kontra wpisane 0°. Do testu aktualizacji użyj APK podpisanego tym samym kluczem. Nie odinstalowuj aplikacji ani nie czyść jej danych, bo konfiguracje są lokalne i nie mają synchronizacji ani eksportu.
3. **Prototyp camber.** Dopiero po teście zapisu dodaj pomiar pojedynczego koła. Skalibruj uchwyt na znanej płaszczyźnie, użyj akcelerometru do kąta względem grawitacji, a żyroskopu do wykrywania ruchu. Powtórz odczyt kilka razy i porównaj z kątomierzem; udostępnij także zapis ręczny i wynik jako niepewny, gdy odczyt jest niestabilny.
4. **Odłóż na później.** Toe wymaga odniesienia do osi podwozia, caster osobnej procedury pomiarowej, a eksport PDF mapowania do kart producentów. Nie deklaruj ich jako gotowych przed walidacją.

Nie dodawaj klucza ani hasła podpisywania do repozytorium. Przechowuj je poza repozytorium i użyj mechanizmu sekretów CI dopiero wtedy, gdy podpisywanie ma być wykonywane przez workflow.
