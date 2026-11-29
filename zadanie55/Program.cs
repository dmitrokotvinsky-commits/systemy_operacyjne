using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

const int K = 3; // Maksymalna liczba aut na moście
const int B = 5; // Maksymalna seria wjazdów z jednej strony, gdy druga czeka
const int autaLewe = 80;
const int autaPrawe = 20; // Ruch z lewej 4x większy niż z prawej

//  Wersja naiwna
Console.WriteLine("\n Wersja NAIWNA:");
var wynikNaiwny = UruchomSymulacje(new MostNaiwny(K), "log_most_naiwny.txt", autaLewe, autaPrawe);
Console.WriteLine($"Max czas oczekiwania LEWA:  {wynikNaiwny.maxLewaMs:F2} ms");
Console.WriteLine($"Max czas oczekiwania PRAWA: {wynikNaiwny.maxPrawaMs:F2} ms");

// Wersja sprawiedliwa
Console.WriteLine("\n Wersja SPRAWIEDLIWA (B=5, FIFO):");
var wynikSprawiedliwy = UruchomSymulacje(new MostSprawiedliwy(K, B), "log_most_sprawiedliwy.txt", autaLewe, autaPrawe);
Console.WriteLine($"Max czas oczekiwania LEWA:  {wynikSprawiedliwy.maxLewaMs:F2} ms");
Console.WriteLine($"Max czas oczekiwania PRAWA: {wynikSprawiedliwy.maxPrawaMs:F2} ms");

// Walidacja logów dla wersji sprawiedliwej
Console.WriteLine("\n Walidacja logów wersji sprawiedliwej:");
SprawdzLogiMostu("log_most_sprawiedliwy.txt", K, B);

// Funkcja uruchamiająca symulację ruchu aut
static (double maxLewaMs, double maxPrawaMs) UruchomSymulacje(IMost most, string plikLogow, int ileLewych, int ilePrawych)
{
    object logLock = new();
    long startZegara = Stopwatch.GetTimestamp();
    using var writer = new StreamWriter(plikLogow, append: false);

    double maxLewa = 0;
    double maxPrawa = 0;
    object statLock = new();

    int lacznieAut = ileLewych + ilePrawych;
    Thread[] auta = new Thread[lacznieAut];
    int idx = 0;

    // Tworzymy 80 aut z lewej strony
    for (int i = 0; i < ileLewych; i++)
    {
        auta[idx] = new Thread(PracaAuta);
        auta[idx].Start(new DaneAuta($"L{i + 1}", Kierunek.Lewy, most, writer, logLock, startZegara, statLock, AktualizujLewa));
        idx++;
    }

    // Tworzymy 20 aut z prawej strony
    for (int i = 0; i < ilePrawych; i++)
    {
        auta[idx] = new Thread(PracaAuta);
        auta[idx].Start(new DaneAuta($"P{i + 1}", Kierunek.Prawy, most, writer, logLock, startZegara, statLock, AktualizujPrawa));
        idx++;
    }

    foreach (var a in auta)
    {
        a.Join();
    }

    return (maxLewa, maxPrawa);

    void AktualizujLewa(double czasMs)
    {
        if (czasMs > maxLewa) maxLewa = czasMs;
    }

    void AktualizujPrawa(double czasMs)
    {
        if (czasMs > maxPrawa) maxPrawa = czasMs;
    }
}

static void PracaAuta(object? obj)
{
    var d = (DaneAuta)obj!;
    var rng = new Random(Thread.CurrentThread.ManagedThreadId);

    // Losowy czas dojazdu do mostu
    Thread.Sleep(rng.Next(1, 40));

    long startCzekania = Stopwatch.GetTimestamp();
    ZapiszLog(d.Writer, d.LogLock, d.StartZegara, "W_WAIT", d.Id, d.Kier);

    // Wjazd na most
    d.Most.Wjedz(d.Kier);

    double czasCzekaniaMs = Stopwatch.GetElapsedTime(startCzekania).TotalMilliseconds;
    lock (d.StatLock)
    {
        d.AktualizujMax(czasCzekaniaMs);
    }

    ZapiszLog(d.Writer, d.LogLock, d.StartZegara, "ENTER", d.Id, d.Kier);

    // Czas przejazdu przez most (10-20 ms)
    Thread.Sleep(rng.Next(10, 21));

    // Zjazd z mostu
    ZapiszLog(d.Writer, d.LogLock, d.StartZegara, "LEAVE", d.Id, d.Kier);
    d.Most.Wyjedz(d.Kier);
}

static void ZapiszLog(StreamWriter writer, object logLock, long startZegara, string zdarzenie, string autoId, Kierunek kier)
{
    lock (logLock)
    {
        long t = (long)Stopwatch.GetElapsedTime(startZegara).TotalMicroseconds;
        writer.WriteLine($"{t};{zdarzenie};{autoId};{kier}");
    }
}

// Walidator logów mostu (jeden kierunek, pojemność <= K, seria <= B)
static void SprawdzLogiMostu(string plik, int maxK, int maxB)
{
    int naMoscie = 0;
    Kierunek? aktualnyKierunek = null;
    int oczekujacyLewy = 0;
    int oczekujacyPrawy = 0;
    int seriaAktualnegoKierunku = 0;

    int bledyKierunku = 0;
    int bledyPojemnosci = 0;
    int bledySerii = 0;

    foreach (string linia in File.ReadLines(plik))
    {
        string[] czesci = linia.Split(';');
        string zdarzenie = czesci[1];
        Kierunek kier = Enum.Parse<Kierunek>(czesci[3]);

        if (zdarzenie == "W_WAIT")
        {
            if (kier == Kierunek.Lewy) oczekujacyLewy++;
            else oczekujacyPrawy++;
        }
        else if (zdarzenie == "ENTER")
        {
            if (kier == Kierunek.Lewy) oczekujacyLewy--;
            else oczekujacyPrawy--;

            // Sprawdzenie kierunku
            if (naMoscie > 0 && aktualnyKierunek != kier)
                bledyKierunku++;

            if (aktualnyKierunek != kier)
            {
                aktualnyKierunek = kier;
                seriaAktualnegoKierunku = 1;
            }
            else
            {
                seriaAktualnegoKierunku++;
            }

            // Sprawdzenie serii B (gdy z naprzeciwka ktoś czeka)
            int czekajacyPrzeciwny = (kier == Kierunek.Lewy) ? oczekujacyPrawy : oczekujacyLewy;
            if (seriaAktualnegoKierunku > maxB && czekajacyPrzeciwny > 0)
                bledySerii++;

            naMoscie++;
            if (naMoscie > maxK)
                bledyPojemnosci++;
        }
        else if (zdarzenie == "LEAVE")
        {
            naMoscie--;
            if (naMoscie == 0)
                aktualnyKierunek = null;
        }
    }

    Console.WriteLine($"Wynik walidacji [{plik}]: błędy kierunku={bledyKierunku}, błędy pojemności={bledyPojemnosci}, błędy serii B={bledySerii}");
}


// Typy pomocnicze i implementacje mostu
public enum Kierunek { Lewy, Prawy }
public interface IMost
{
    void Wjedz(Kierunek kier);
    void Wyjedz(Kierunek kier);
}

public sealed record DaneAuta(
    string Id,
    Kierunek Kier,
    IMost Most,
    StreamWriter Writer,
    object LogLock,
    long StartZegara,
    object StatLock,
    Action<double> AktualizujMax);

//Wersja NAIWNA (grozi zagłodzeniem strony prawej)
public sealed class MostNaiwny : IMost
{
    private readonly object _lock = new();
    private readonly int _pojemnosc;
    private int _naMoscie = 0;
    private Kierunek _kierunekRuchu = Kierunek.Lewy;

    public MostNaiwny(int pojemnosc)
    {
        _pojemnosc = pojemnosc;
    }

    public void Wjedz(Kierunek kier)
    {
        lock (_lock)
        {
            while (_naMoscie > 0 && (_kierunekRuchu != kier || _naMoscie == _pojemnosc))
            {
                Monitor.Wait(_lock);
            }

            _kierunekRuchu = kier;
            _naMoscie++;
        }
    }

    public void Wyjedz(Kierunek kier)
    {
        lock (_lock)
        {
            _naMoscie--;
            Monitor.PulseAll(_lock);
        }
    }
}

//  Wersja SPRAWIEDLIWA (limit serii B=5 przy oczekujących oraz kolejka FIFO dla kierunku)
public sealed class MostSprawiedliwy : IMost
{
    private readonly object _lock = new();
    private readonly int _pojemnosc;
    private readonly int _maxSeria;

    private int _naMoscie = 0;
    private Kierunek _kierunekRuchu = Kierunek.Lewy;
    private int _seriaWjazdow = 0;

    // Kolejki FIFO dla każdego kierunku (przechowują numery biletów aut)
    private readonly Queue<long> _kolejkaLewa = new();
    private readonly Queue<long> _kolejkaPrawa = new();
    private long _nastepnyBilet = 0;

    public MostSprawiedliwy(int pojemnosc, int maxSeria)
    {
        _pojemnosc = pojemnosc;
        _maxSeria = maxSeria;
    }

    public void Wjedz(Kierunek kier)
    {
        lock (_lock)
        {
            long mojBilet = _nastepnyBilet++;
            var mojaKolejka = (kier == Kierunek.Lewy) ? _kolejkaLewa : _kolejkaPrawa;
            var przeciwnaKolejka = (kier == Kierunek.Lewy) ? _kolejkaPrawa : _kolejkaLewa;

            mojaKolejka.Enqueue(mojBilet);

            while (true)
            {
                // Muszę być pierwszy w kolejce swojego kierunku
                bool mojaKolej = (mojaKolejka.Peek() == mojBilet);

                // Czy most jest wolny lub jedzie mój kierunek i jest miejsce
                bool miejsceNaMoscie = (_naMoscie == 0) || (_kierunekRuchu == kier && _naMoscie < _pojemnosc);

                // Czy nie przekroczyliśmy limitu serii B, gdy po drugiej stronie ktoś czeka
                bool limitSeriiOk = (_naMoscie == 0) || (_seriaWjazdow < _maxSeria) || (przeciwnaKolejka.Count == 0);

                // Jeśli most jest pusty, ale z naprzeciwka czekają auta po naszej długiej serii - ustępujemy im
                bool ustapPrzeciwnemu = (_naMoscie == 0 && _kierunekRuchu == kier && _seriaWjazdow >= _maxSeria && przeciwnaKolejka.Count > 0);

                if (mojaKolej && miejsceNaMoscie && limitSeriiOk && !ustapPrzeciwnemu)
                {
                    break;
                }

                Monitor.Wait(_lock);
            }

            mojaKolejka.Dequeue();

            if (_kierunekRuchu != kier)
            {
                _kierunekRuchu = kier;
                _seriaWjazdow = 1;
            }
            else
            {
                _seriaWjazdow++;
            }

            _naMoscie++;
            Monitor.PulseAll(_lock);
        }
    }

    public void Wyjedz(Kierunek kier)
    {
        lock (_lock)
        {
            _naMoscie--;
            Monitor.PulseAll(_lock);
        }
    }
}