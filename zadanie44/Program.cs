using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

const int liczbaWatkow = 30;

// Wspólne prymitywy synchronizacji z możliwością natychmiastowego wybudzenia przy końcu
var pauza = new ZdarzenieReczne(ustawione: true); // true = wątki mogą pracować (brak pauzy)
var semafor = new Semafor(2);                      // tylko 2 wątki naraz
var bufor = new BuforOgraniczony<int>(5);          // mały bufor, żeby część wątków czekała na Wstaw

bool koniecProgramu = false;

Thread[] watki = new Thread[liczbaWatkow];

for (int i = 0; i < liczbaWatkow; i++)
{
    int id = i;
    watki[i] = new Thread(PracaWatku);
    watki[i].Start(id);
}

Console.WriteLine("Uruchomiono 30 wątków roboczych");
Thread.Sleep(500);

// Test PAUZY
Console.WriteLine("Włączam PAUZĘ (Wyzeruj) na 1 sekundę");
pauza.Wyzeruj();
Thread.Sleep(1000);

Console.WriteLine("Wznawiam pracę (Ustaw) na 500 ms");
pauza.Ustaw();
Thread.Sleep(500);

// Ponownie włączamy pauzę przed zamknięciem, aby sprawdzić,
// czy program zakończy się < 2 s nawet gdy wątki stoją na pauzie, semaforze i buforze
Console.WriteLine("Włączam pauzę i inicjuję łagodne zakończenie programu");
pauza.Wyzeruj();

long startZamykania = Stopwatch.GetTimestamp();

//  Ustawiamy flagę końca
Volatile.Write(ref koniecProgramu, true);

// Budzimy wszystkie czekające wątki we wszystkich prymitywach
pauza.Ustaw();       // odblokowuje wątki stojące na pauzie
semafor.Przerwij();  // budzi wątki czekające w semaforze
bufor.Zamknij();     // budzi wątki czekające na wolne miejsce w buforze

// Czekamy na zakończenie wszystkich 30 wątków
foreach (var w in watki)
{
    w.Join();
}

double czasZamykaniaMs = Stopwatch.GetElapsedTime(startZamykania).TotalMilliseconds;
Console.WriteLine($"Wszystkie {liczbaWatkow} wątków zakończone poprawnie w czasie: {czasZamykaniaMs:F2} ms (limit: 2000 ms).");

void PracaWatku(object? obj)
{
    int id = (int)obj!;
    while (!Volatile.Read(ref koniecProgramu))
    {
        // 1. Czekamy, jeśli aktywna jest pauza
        pauza.Czekaj(CzyKoniec);
        if (Volatile.Read(ref koniecProgramu)) break;

        // 2. Próba wejścia do semafora
        if (!semafor.P(CzyKoniec))
            break;

        try
        {
            if (Volatile.Read(ref koniecProgramu)) break;

            // 3. Próba wstawienia danych do ograniczonego bufora
            bufor.Wstaw(id);

            // Symulacja krótkiej pracy
            Thread.Sleep(50);
        }
        finally
        {
            semafor.V();
        }
    }
}

// Funkcja pomocnicza sprawdzająca flagę końca 
bool CzyKoniec()
{
    return Volatile.Read(ref koniecProgramu);
}

// Klasa ZdarzenieReczne (ManualResetEvent na Monitor)
public sealed class ZdarzenieReczne
{
    private readonly object _lock = new();
    private bool _ustawione;

    public ZdarzenieReczne(bool ustawione = false)
    {
        _ustawione = ustawione;
    }

    // Otwiera bramkę i budzi wszystkie czekające wątki
    public void Ustaw()
    {
        lock (_lock)
        {
            _ustawione = true;
            Monitor.PulseAll(_lock);
        }
    }

    // Zamyka bramkę (kolejne wywołania Czekaj będą blokować wątki)
    public void Wyzeruj()
    {
        lock (_lock)
        {
            _ustawione = false;
        }
    }

    // Czeka, aż zdarzenie zostanie ustawione (lub warunek przerwania zwróci true)
    public void Czekaj(Func<bool>? czyPrzerwac = null)
    {
        lock (_lock)
        {
            while (!_ustawione && (czyPrzerwac == null || !czyPrzerwac()))
            {
                Monitor.Wait(_lock);
            }
        }
    }
}

// Semafor z obsługą bezpiecznego wybudzenia przy zamykaniu programu
public sealed class Semafor
{
    private readonly object _lock = new();
    private int _wolne;
    private bool _przerwano = false;

    public Semafor(int poczatkowo)
    {
        _wolne = poczatkowo;
    }

    public bool P(Func<bool>? czyPrzerwac = null)
    {
        lock (_lock)
        {
            while (_wolne == 0 && !_przerwano && (czyPrzerwac == null || !czyPrzerwac()))
            {
                Monitor.Wait(_lock);
            }

            if (_przerwano || (czyPrzerwac != null && czyPrzerwac()))
                return false;

            _wolne--;
            return true;
        }
    }

    public void V()
    {
        lock (_lock)
        {
            _wolne++;
            Monitor.Pulse(_lock);
        }
    }

    public void Przerwij()
    {
        lock (_lock)
        {
            _przerwano = true;
            Monitor.PulseAll(_lock);
        }
    }
}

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
            while (_kolejka.Count == _pojemnosc && !_zamkniety)
            {
                Monitor.Wait(_lock);
            }

            if (_zamkniety) return;

            _kolejka.Enqueue(x);
            Monitor.PulseAll(_lock);
        }
    }

    public void Zamknij()
    {
        lock (_lock)
        {
            _zamkniety = true;
            Monitor.PulseAll(_lock);
        }
    }
}