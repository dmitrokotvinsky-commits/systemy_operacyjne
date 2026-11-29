Zadanie 1. Semafor zliczający
Test (20 wątków, limit 3, 50 wejść): max w sekcji = `3`, błędów przekroczenia = `0` (`False`).
Liczenie czasu po fałszywym wybudzeniu: Przed pętlą `while` zapisuję czas startu (`Stopwatch.GetTimestamp()`).
W każdej iteracji odejmuję czas, który już minął, od `limitMs` i w `Monitor.Wait` czekam tylko przez pozostały czas (`zostaloMs`).

Zadanie 2. Semafor sprawiedliwy (FIFO)

| Typ semafora | Wątki | Wejścia | Wyprzedzenia |
| Zwykły (Zadanie 1) | 30 | 10 000 | 1299 |
| Sprawiedliwy FIFO (Zadanie 2) | 30 | 10 000 | 244 |

(Mała liczba wyprzedzeń w FIFO wynika tylko z tego, że wątek w teście bierze numer przed wejściem do `lock` w semaforze).

Dlaczego `PulseAll` zamiast `Pulse`? Każdy wątek czeka na swój konkretny numer biletu. 
`Pulse` budzi jeden losowy wątek — jeśli obudzi się wątek ze złym numerem, to wróci spać i sygnał przepadnie (deadlock).
Scenariusz zawieszenia: Semafor = 1. Wątek A (bilet 0) wchodzi, B (1) i C (2) śpią. A wychodzi i robi `Pulse()`. 
System budzi C (bilet 2), który widzi, że kolej ma 1, więc wraca spać. Wątek B nigdy się nie obudzi.

Zadanie 3. Bufor ograniczony i logger

| Wersja kodu | Zapisano | Błędy kolejności `t` | Duplikaty | Braki `n` |
| Czas `t` pobierany przed `Wstaw` | 20 000 / 20 000 | 6197 | 0 | 0 |
| Czas `t` pobierany wewnątrz `Wstaw` | 20 000 / 20 000 | 0 | 0 | 0 |

Wyjaśnienie: Gdy czas pobieramy przed `Wstaw()`, wątek może zostać wywłaszczony przed wejściem do `lock` i inny wątek z większym `t`
wrzuci zdarzenie szybciej. Pobranie czasu wewnątrz `lock` robi to atomowo, więc `t` jest zawsze niemalejące.

| Pojemność bufora | Zdarzenia | Czas [ms] | Przepustowość [zdarzeń/s] |
| 1 | 20 000 | 325,35 | 61 472 |
| 16 | 20 000 | 151,92 | 131 648 |
| 1024 | 20 000 | 134,23 | 148 999 |

Zadanie 4. Pauza i łagodne zakończenie
 Zaimplementowano `ZdarzenieReczne` (`Ustaw`, `Wyzeruj`, `Czekaj`) dla 30 wątków.
 Przy zamykaniu ustawiamy flagę końca (`Volatile.Write`), budzimy wszystkie czekające wątki (`pauza.Ustaw()`, `semafor.Przerwij()`, `bufor.Zamknij()`) 
 i robimy `Join()`.
 Czas zamknięcia wszystkich 30 wątków:`62,69 ms` (limit: 2000 ms).

Zadanie 5. Most jednopasmowy ($K=3$, 80 aut lewa, 20 prawa)

| Wersja mostu | Max czas LEWA [ms] | Max czas PRAWA [ms] | Błędy walidacji |
| Wersja naiwna | 693,16 | 755,90 | — |
| Wersja sprawiedliwa ($B=5$, FIFO) | 872,33 | 389,84 | 0 / 0 / 0 |

Obserwacja: W wersji naiwnej ciągły ruch z lewej głodzi prawą stronę. 
			Limit $B=5$ aut z rzędu wymusza przepuszczenie drugiej strony i skraca czas oczekiwania z prawej prawie o połowę.

Pytania kontrolne

1. Fałszywe wybudzenie i pętla `while`: Wątek może obudzić się mimo braku `Pulse` albo inny wątek zdąży zająć zasób przed nim. 
Pętla `while` wymusza ponowne sprawdzenie warunku po obudzeniu.
2. `Pulse` vs `PulseAll`: `Pulse` budzi jeden wątek (bezpieczne tylko gdy wszystkie czekają na ten sam warunek, np. zwykły semafor). 
PulseAll` budzi wszystkie (konieczne przy różnych warunkach, np. bilety w FIFO lub kierunki na moście).
3. Utracone powiadomienie: Występuje, gdy `Pulse` wykona się tuż przed tym, jak inny wątek sprawdzi warunek i zaśnie.
`Monitor` temu zapobiega, bo sprawdzanie warunku i wysyłanie sygnału odbywa się pod tym samym `lock`.
4. Brak głodzenia w FIFO i koszt:Wątki wchodzą ściśle po kolei według numerów biletów (`_obslugiwany++`).
Kosztem jest mniejsza wydajność przez ciągłe wybudzanie wszystkich wątków (`PulseAll`) i czekanie na konkretny numer.
5. Miejsce nadawania czasu w loggerze: Wewnątrz `lock` w metodzie wstawiającej do bufora, 
aby pobranie czasu i wrzucenie do kolejki było jedną niepodzielną operacją.
6. Związek mostu ze zwężeniem `W` w projekcie: Most to dokładnie ten sam problem co zwężenie `W` — limit miejsc $K$,
ruch tylko w jedną stronę naraz i ochrona przed zagłodzeniem przez limit serii $B$ i kolejki FIFO.