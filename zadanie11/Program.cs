using System;
using System.Diagnostics;
using System.Threading;

int liczbaWatkow = 20;
int limit = 3;
int wejscia = 50;

Semafor semafor = new Semafor(limit);
int obecni = 0;
int maxObecnych = 0;
bool blad = false;

Thread[] watki = new Thread[liczbaWatkow];

for (int i = 0; i < liczbaWatkow; i++)
{
    watki[i] = new Thread(() =>
    {
        Random rng = new Random(Thread.CurrentThread.ManagedThreadId);
        for (int j = 0; j < wejscia; j++)
        {
            // Wejście do sekcji krytycznej
            semafor.P();

            int aktualnie = Interlocked.Increment(ref obecni);

            // Sprawdzenie, czy w sekcji nie ma więcej niż 3 wątki
            if (aktualnie > limit) blad = true;
            if (aktualnie > maxObecnych) maxObecnych = aktualnie;

            // Symulacja pracy w sekcji (1-5 ms)
            Thread.Sleep(rng.Next(1, 6));

            // Wyjście z sekcji krytycznej
            Interlocked.Decrement(ref obecni);
            semafor.V();
        }
    });
}

// Uruchomienie i oczekiwanie na zakończenie wszystkich wątków
foreach (var w in watki) w.Start();
foreach (var w in watki) w.Join();

Console.WriteLine($"Koniec. Max w sekcji: {maxObecnych} (limit {limit}). Błąd: {blad}");

// Implementacja semafora zliczającego wyłącznie na Monitor
public sealed class Semafor
{
    private readonly object _lock = new();
    private int _wolne;

    public Semafor(int poczatkowo)
    {
        _wolne = poczatkowo;
    }

    public void P()
    {
        lock (_lock)
        {
            // Pętla while chroni przed fałszywym wybudzeniem (spurious wakeup)
            while (_wolne == 0)
            {
                Monitor.Wait(_lock);
            }
            _wolne--;
        }
    }

    public bool P(int limitMs)
    {
        // Zapisujemy czas startu przy użyciu monotonicznego zegara
        long start = Stopwatch.GetTimestamp();

        lock (_lock)
        {
            while (_wolne == 0)
            {
                // Obliczamy ile czasu już upłynęło i ile jeszcze zostało
                int mineloMs = (int)Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                int zostaloMs = limitMs - mineloMs;

                // Jeśli czas minął, przerywamy oczekiwanie
                if (zostaloMs <= 0)
                    return false;

                // Czekamy tylko przez pozostały czas
                Monitor.Wait(_lock, zostaloMs);
            }
            _wolne--;
            return true;
        }
    }

    public void V()
    {
        lock (_lock)
        {
            _wolne++;
            // Budzimy jeden oczekujący wątek, ponieważ zwolniło się jedno miejsce
            Monitor.Pulse(_lock);
        }
    }
}