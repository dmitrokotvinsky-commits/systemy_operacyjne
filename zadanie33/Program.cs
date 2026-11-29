using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading;

const int liczbaProducentow = 10;
const int zdarzenNaProducenta = 2000; // Łącznie 20 000 zdarzeń na test

// Demonstracja BŁĘDNEGO podejścia (pobranie czasu przed Wstaw)
Console.WriteLine("\n Test BŁĘDNY (czas t pobierany PRZED Wstaw):");
UruchomTestLoggera(pojemnosc: 16, plik: "log_bledny.jsonl", czasWewnatrzWstaw: false);
SprawdzPlikLogow("log_bledny.jsonl", liczbaProducentow, zdarzenNaProducenta);

// Demonstracja POPRAWNEGO podejścia (czas t pobierany WEWNĄTRZ Wstaw)
Console.WriteLine("\n Test POPRAWNY (czas t pobierany WEWNĄTRZ Wstaw):");
UruchomTestLoggera(pojemnosc: 16, plik: "log_poprawny.jsonl", czasWewnatrzWstaw: true);
SprawdzPlikLogow("log_poprawny.jsonl", liczbaProducentow, zdarzenNaProducenta);

// Pomiar przepustowości dla pojemności: 1, 16, 1024
Console.WriteLine("\n Pomiar przepustowości (zdarzeń/s):");
int[] pojemnosci = { 1, 16, 1024 };

foreach (int poj in pojemnosci)
{
    double zdarzenNaSekunde = UruchomTestLoggera(poj, $"log_poj_{poj}.jsonl", czasWewnatrzWstaw: true, cicho: true);
    int lacznie = liczbaProducentow * zdarzenNaProducenta;
    double czasMs = (lacznie / zdarzenNaSekunde) * 1000.0;
    Console.WriteLine($"Pojemność: {poj,-4} | Zdarzeń: {lacznie} | Czas: {czasMs:F2} ms | Przepustowość: {zdarzenNaSekunde:F0} zdarzeń/s");
}

// Funkcja uruchamiająca producentów oraz wątek zapisujący do pliku
static double UruchomTestLoggera(int pojemnosc, string plik, bool czasWewnatrzWstaw, bool cicho = false)
{
    var zegar = new ZegarSymulacji();
    var bufor = new BuforOgraniczony<Zdarzenie>(pojemnosc);
    long zapisanePrzezLogger = 0;

    // Wątek konsumenta (loggera) - zapisuje zdarzenia w formacie JSON Lines
    Thread watekLoggera = new Thread(() =>
    {
        using var writer = new StreamWriter(plik, append: false);
        while (bufor.Pobierz(out Zdarzenie z))
        {
            string json = JsonSerializer.Serialize(z);
            writer.WriteLine(json);
            zapisanePrzezLogger++;
        }
    });

    // Wątki producentów
    Thread[] producenci = new Thread[liczbaProducentow];
    for (int i = 0; i < liczbaProducentow; i++)
    {
        string idProducenta = $"P{i}";
        producenci[i] = new Thread(() =>
        {
            for (int n = 1; n <= zdarzenNaProducenta; n++)
            {
                if (czasWewnatrzWstaw)
                {
                    // WERSJA POPRAWNA: czas t nadawany atomowo wewnątrz sekcji krytycznej bufora
                    var zd = new Zdarzenie(0, "TICK", idProducenta, n);
                    bufor.WstawZeZnacznikiemCzasu(zd, zegar);
                }
                else
                {
                    // WERSJA BŁĘDNA: wątek pobiera czas przed wejściem do bufora,
                    // może zostać wywłaszczony przez OS przed wywołaniem Wstaw()
                    long t = zegar.PobierzCzas();
                    Thread.Yield(); // Ułatwia ujawnienie wyścigu wątków
                    var zd = new Zdarzenie(t, "TICK", idProducenta, n);
                    bufor.Wstaw(zd);
                }
            }
        });
    }

    long start = Stopwatch.GetTimestamp();

    watekLoggera.Start();
    foreach (var p in producenci) p.Start();

    // Czekamy na zakończenie wszystkich producentów, potem zamykamy bufor
    foreach (var p in producenci) p.Join();
    bufor.Zamknij();
    watekLoggera.Join();

    double sekundy = Stopwatch.GetElapsedTime(start).TotalSeconds;
    long oczekiwane = liczbaProducentow * zdarzenNaProducenta;

    if (!cicho)
        Console.WriteLine($"Zapisano zdarzeń: {zapisanePrzezLogger} / {oczekiwane}");

    return oczekiwane / sekundy;
}

// Walidator pliku logów (monotoniczność t, brak duplikatów i braków n)
static void SprawdzPlikLogow(string plik, int liczbaProd, int zdarzenNaProd)
{
    long poprzednieT = -1;
    int bledyMonotonicznosci = 0;
    int duplikaty = 0;
    int lacznieWierszy = 0;

    // Słownik do śledzenia odebranych numerów 'n' dla każdego producenta
    var odebrane = new Dictionary<string, HashSet<int>>();
    for (int i = 0; i < liczbaProd; i++)
        odebrane[$"P{i}"] = new HashSet<int>();

    foreach (string linia in File.ReadLines(plik))
    {
        lacznieWierszy++;
        var z = JsonSerializer.Deserialize<Zdarzenie>(linia)!;

        //  Sprawdzenie monotoniczności t (niemalejące)
        if (z.t < poprzednieT)
            bledyMonotonicznosci++;
        poprzednieT = z.t;

        //  Sprawdzenie duplikatów dla danego producenta
        if (!odebrane[z.id].Add(z.n))
            duplikaty++;
    }

    //  Sprawdzenie braków w numeracji od 1 do zdarzenNaProd
    int braki = 0;
    foreach (var kvp in odebrane)
    {
        for (int n = 1; n <= zdarzenNaProd; n++)
        {
            if (!kvp.Value.Contains(n))
                braki++;
        }
    }

    Console.WriteLine($"Wynik walidacji [{plik}]: wierszy={lacznieWierszy}, błędy kolejności t={bledyMonotonicznosci}, duplikaty={duplikaty}, braki={braki}");
}
// Struktura zdarzenia JSON oraz ZegarSymulacji 
public record Zdarzenie(long t, string ev, string id, int n);

public sealed class ZegarSymulacji
{
    private readonly long _start = Stopwatch.GetTimestamp();
    // Zwraca czas w mikrosekundach od startu symulacji
    public long PobierzCzas() => (long)Stopwatch.GetElapsedTime(_start).TotalMicroseconds;
}

// Klasa BuforOgraniczony<T> zaimplementowana wyłącznie na Monitor
public sealed class BuforOgraniczony<T>
{
    private readonly object _lock = new();
    private readonly Queue<T> _kolejka;
    private readonly int _pojemnosc;
    private bool _zamkniety = false;

    public BuforOgraniczony(int pojemnosc)
    {
        _pojemnosc = pojemnosc;
        _kolejka = new Queue<T>(pojemnosc);
    }

    public void Wstaw(T x)
    {
        lock (_lock)
        {
            // Czekamy, gdy bufor jest pełny i nie został zamknięty
            while (_kolejka.Count == _pojemnosc && !_zamkniety)
            {
                Monitor.Wait(_lock);
            }

            if (_zamkniety) return;

            _kolejka.Enqueue(x);
            // Budzimy konsumenta czekającego na dane
            Monitor.PulseAll(_lock);
        }
    }

    // Wariant dla loggera: nadaje znacznik czasu wewnątrz sekcji krytycznej bufora
    public void WstawZeZnacznikiemCzasu(Zdarzenie szablon, ZegarSymulacji zegar)
    {
        lock (_lock)
        {
            while (_kolejka.Count == _pojemnosc && !_zamkniety)
            {
                Monitor.Wait(_lock);
            }

            if (_zamkniety) return;

            // Pobieramy czas i wstawiamy do kolejki atomowo pod jednym lockiem
            var zdarzenieZCzasem = szablon with { t = zegar.PobierzCzas() };
            _kolejka.Enqueue((T)(object)zdarzenieZCzasem);
            Monitor.PulseAll(_lock);
        }
    }

    public bool Pobierz(out T x)
    {
        lock (_lock)
        {
            // Czekamy, dopóki bufor jest pusty, ale nadal otwarty
            while (_kolejka.Count == 0 && !_zamkniety)
            {
                Monitor.Wait(_lock);
            }

            // Jeśli bufor jest zamknięty i pusty, kończymy pracę konsumenta
            if (_kolejka.Count == 0 && _zamkniety)
            {
                x = default!;
                return false;
            }

            x = _kolejka.Dequeue();
            // Budzimy producentów czekających na wolne miejsce
            Monitor.PulseAll(_lock);
            return true;
        }
    }

    public void Zamknij()
    {
        lock (_lock)
        {
            _zamkniety = true;
            // Budzimy wszystkich czekających (zarówno producentów, jak i konsumentów)
            Monitor.PulseAll(_lock);
        }
    }
}