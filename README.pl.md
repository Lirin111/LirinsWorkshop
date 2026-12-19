# Lirin's Workshop

Inne języki: [English](README.md), [Français](README.fr.md), [繁體中文](README.zh-Hant.md)

Lirin's Workshop to mały program dla Windows przeznaczony dla niewidomych graczy. Pokazuje wszystkie mody dostępności opublikowane przez Lirin111 na GitHubie, odnajduje Twoje gry oraz jednym klawiszem instaluje, aktualizuje i usuwa mody. Działa w pełni z klawiatury oraz z NVDA, JAWS i Narratorem.

Lirin's Workshop nie jest powiązany z twórcami gier.

## Pobieranie

Instalator pobierzesz stąd: https://github.com/Lirin111/LirinsWorkshop/releases/latest/download/LirinsWorkshopSetup.exe

Ten link zawsze prowadzi do najnowszej wersji. Na stronie wydań jest suma kontrolna sha256 każdego instalatora: https://github.com/Lirin111/LirinsWorkshop/releases

## Instalacja Lirin's Workshop

1. Uruchom LirinsWorkshopSetup.exe. Uprawnienia administratora nie są potrzebne.
2. Wybierz język instalatora i naciśnij Enter.
3. Instalator proponuje folder w Twoim profilu użytkownika. Naciśnij Enter, aby go przyjąć.
4. Jeśli chcesz skrót na pulpicie, zaznacz „Utwórz skrót na pulpicie” spacją, a potem naciśnij Enter, aby zainstalować.
5. Na ostatniej stronie opcja „Uruchom Lirin's Workshop” jest zaznaczona. Naciśnij Enter, aby zakończyć.

Lirin's Workshop pojawi się w menu Start oraz w Ustawieniach Windows, w sekcji Aplikacje. Program sam dba o aktualizacje: gdy jest nowa wersja, pyta o zgodę, pobiera ją, sprawdza, instaluje i uruchamia się ponownie.

### Gdy Windows ostrzega przed instalatorem

Instalator nie jest podpisany płatnym certyfikatem, więc przy pierwszym uruchomieniu Windows SmartScreen może pokazać komunikat „System Windows ochronił ten komputer”. Aby kontynuować:

1. Naciskaj Tab, aż dojdziesz do linku „Więcej informacji”, i naciśnij Enter.
2. Pojawi się przycisk „Uruchom mimo to”. Naciskaj Tab, aż do niego dojdziesz, i naciśnij Enter.

Jeśli przeglądarka napisze, że plik „nie jest często pobierany”, otwórz listę pobranych plików, otwórz menu pliku (w Edge: przycisk „Więcej akcji” obok pliku), wybierz Zachowaj i potwierdź przyciskiem „Zachowaj mimo to”.

Nie wyłączaj w tym celu SmartScreen ani programu antywirusowego. Możesz sprawdzić, czy plik jest oryginalny, porównując jego sumę sha256 z tą w opisie wydania; w PowerShellu: Get-FileHash LirinsWorkshopSetup.exe

## Korzystanie z Lirin's Workshop

Okno zawiera kolejno: Pokaż (filtr), Szukaj, listę modów, Szczegóły, przyciski dla zaznaczonego moda, Aktualizuj wszystkie, Sprawdź aktualizacje, Ustawienia, Pomoc oraz pole Status.

Lista ma kolumny Mod, Stan, Zainstalowana wersja, Najnowsza wersja i Gra. Stan jest zawsze opisany słowami, na przykład „dostępna aktualizacja”, „zainstalowany”, „niezainstalowany, gra znaleziona”, „gra nie znaleziona”, „nowy” albo „instalacja ręczna”.

Aby zainstalować mod, zaznacz go i naciśnij Enter. Lirin's Workshop pobiera mod, sprawdza pobrany plik, robi kopię każdego zastępowanego pliku gry, instaluje program ładujący mody, na przykład MelonLoader, jeśli mod go potrzebuje, i sprawdza wynik. Jeśli coś się nie uda, wszystkie zmiany są cofane. Odinstalowanie przywraca folder gry do poprzedniego stanu; pliki zmienione przez Ciebie po instalacji zostają.

Przy każdym uruchomieniu Lirin's Workshop sprawdza, czy jest jego nowa wersja, aktualizacje Twoich modów i nowe mody. Usłyszysz jedno krótkie podsumowanie, na przykład „2 aktualizacje modów, 1 nowy mod: Example Access.”

## Klawisze

- Tab i Shift+Tab: przechodzenie między elementami.
- Strzałki w górę i w dół, Home, End, Page Up, Page Down albo pierwsze litery nazwy: poruszanie się po liście.
- Enter na liście: instaluje lub aktualizuje zaznaczony mod.
- Delete na liście: odinstalowuje zaznaczony mod, po pytaniu.
- Klawisz kontekstowy lub Shift+F10: menu ze wszystkimi akcjami dla zaznaczonego moda.
- F5: ponowne sprawdzenie gier, modów i aktualizacji.
- Ctrl+F: przejście do pola Szukaj.
- Ctrl+U: aktualizacja wszystkich modów, które mają aktualizację.
- Ctrl+L: przejście do listy.
- Ctrl+przecinek: Ustawienia.
- F1: Pomoc.
- Escape: czyści wyszukiwanie albo zamyka okno dialogowe.
- Alt+F4: zamyka Lirin's Workshop.
- Każdy przycisk i każda etykieta ma też własną literę z klawiszem Alt, którą czytniki ekranu odczytują.

## Obsługiwane gry i mody

- Broken Sword - Shadow of the Templars: Reforged: Broken Sword Reforged Access (Steam, GOG)
- Gibbous - A Cthulhu Adventure: Gibbous Access (Steam, GOG)
- The Secret of Monkey Island: Special Edition: Monkey Island Access (Steam, GOG)
- Overclocked: A History of Violence: Overclocked Access (Steam, GOG)
- The Longest Journey: The Longest Journey Access (Steam, GOG). Otwiera się własne okno instalatora.
- The Witcher: Enhanced Edition: Witcher Access (Steam, GOG). Windows prosi o uprawnienia administratora.
- Jitsu Squad: Jitsu Squad Accessibility (Steam). Otwiera się własne okno instalatora.
- MARVEL Cosmic Invasion: MARVEL Cosmic Invasion Accessibility (Steam). Otwiera się własne okno instalatora.
- Teenage Mutant Ninja Turtles: Shredder's Revenge: TMNT: Shredder's Revenge Accessibility (Steam). Otwiera się własne okno instalatora.
- The Drifter: The Drifter Accessibility Mod (Steam, GOG)
- Vampire Crawlers: Vampire Crawlers Accessibility (Steam)
- Hand of Fate: Hand of Fate Accessibility (Steam)
- Hand of Fate 2: Hand of Fate 2 Accessibility (Steam, GOG)
- Silence: Silence Access (Steam)
- A Space for the Unbound: A Space for the Unbound Accessibility (Steam, GOG)
- Loco Motive: Loco Motive Accessibility (Steam, GOG)
- Slots and Daggers: Slots and Daggers Access (Steam)
- Hades II: Hades II Blind Accessibility (Steam, Epic), instalowany z Thunderstore razem z Hell2Modding

Nowe mody opublikowane przez Lirin111 pojawiają się na liście same, bez nowej wersji Lirin's Workshop.

## Problemy i rozwiązania

- Gra nie została znaleziona: zaznacz mod i użyj przycisku Wybierz folder gry. Wskaż folder, w którym jest gra.
- „gra jest aktualizowana”: Steam pobiera grę. Poczekaj, aż skończy, i naciśnij F5.
- „nieaktywny po aktualizacji gry”: gra została zaktualizowana i wyłączyła mod. Zainstaluj mod ponownie.
- „nieobsługiwana wersja gry”: mod działa tylko z jedną wersją gry. Poczekaj na aktualizację moda.
- Windows prosi o uprawnienia: folder gry jest chroniony albo instalator moda wymaga uprawnień administratora. Sam Lirin's Workshop nigdy nie działa jako administrator.
- Brak mowy w grze: uruchom czytnik ekranu przed grą.
- Pierwsze uruchomienie gry z MelonLoaderem trwa długo i w ciszy. To normalne.
- Brak internetu: widać listę z ostatniego sprawdzenia.
- Coś innego: otwórz Ustawienia, wybierz „Otwórz folder dziennika” i dołącz najnowszy plik dziennika do zgłoszenia na https://github.com/Lirin111/LirinsWorkshop/issues

## Prywatność

Lirin's Workshop pobiera pliki tylko z GitHuba (repozytoria Lirin111 i MelonLoader) oraz z Thunderstore. Nie wysyła żadnych danych osobowych i nie zbiera telemetrii.

## Autorzy i licencje

Lirin's Workshop i mody tworzy Lirin111. Mowa korzysta z biblioteki Tolk autorstwa Davy'ego Kagera, NVDA Controller Client od NV Access oraz System Access API. Instalator powstał w Inno Setup autorstwa Jordana Russella i Martijna Laana. Mody mogą korzystać z MelonLoadera od LavaGang, a mody do Hades II z pakietów Hell2Modding i SGG_Modding. Pełna lista i teksty licencji są w pliku THIRD-PARTY-NOTICES.txt.
