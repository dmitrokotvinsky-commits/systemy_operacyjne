using System;
using System.Threading;

const int liczbaWatkow = 30;
const int wszystkichWejsc = 10000;
const int limitSemafora = 3;

Console.WriteLine("Uruchamianie testów (30 wątków, 10 000 wejść)");

//  Test zwykłego semafora z Zadania 1
long wyprzedzeniaZwykly = TestujWyprzedzenia(new Semafor(limitSemafora), liczbaWatkow, wszystkichWejsc);

//  Test sprawiedliwego semafora FIFO z Zadania 2
long wyprzedzeniaFifo = TestujWyprzedzenia(new SemaforFIFO(limitSemafora), liczbaWatkow, wszystkichWejsc);

// Tabela wyników
Console.WriteLine();
Console.WriteLine("| Typ semafora | Liczba wątków | Liczba wejść | Liczba wyprzedzeń |");
Console.WriteLine($"| Zwykły (Zadanie 1) | {liczbaWatkow} | {wszystkichWejsc} | {wyprzedzeniaZwykly} |");
Console.WriteLine($"| Sprawiedliwy FIFO (Zadanie 2) | {liczbaWatkow} | {wszystkichWejsc} | {wyprzedzeniaFifo} |");

// Funkcja mierząca liczbę wyprzedzeń (przyjmuje bezpośrednio obiekt ISemafor)
static long TestujWyprzedzenia(ISemafor semafor, int liczbaWatkow, int wszystkichWejsc)
{
    object pomiarLock = new();
    long nrZgloszenia = 0;
    long maxWejscieDoTejPory = -1;
    long wyprzedzenia = 0;
    int licznikWejsc = 0;

    Thread[] watki = new Thread[liczbaWatkow];

    for (int i = 0; i < liczbaWatkow; i++)
    {
        watki[i] = new Thread(() =>
        {
            while (true)
            {
                if (Interlocked.Increment(ref licznikWejsc) > wszystkichWejsc)
                    break;

                // Rejestrujemy kolejność wywołania P()
                long mojNumer = Interlocked.Increment(ref nrZgloszenia);

                semafor.P();

                // Sprawdzamy, czy ktoś z wyższym numerem wszedł przed nami
                lock (pomiarLock)
                {
                    if (mojNumer < maxWejscieDoTejPory)
                        wyprzedzenia++;
                    else
                        maxWejscieDoTejPory = mojNumer;
                }

                Thread.SpinWait(500);

                semafor.V();
            }
        });
    }

    foreach (var w in watki) w.Start();
    foreach (var w in watki) w.Join();

    return wyprzedzenia;
}

// Wspólny interfejs dla obu semaforów
public interface ISemafor
{
    void P();
    void V();
}

// Klasa Semafor z Zadania 1
public sealed class Semafor : ISemafor
{
    private readonly object _lock = new();
    private int _wolne;

    public Semafor(int poczatkowo) => _wolne = poczatkowo;

    public void P()
    {
        lock (_lock)
        {
            while (_wolne == 0)
                Monitor.Wait(_lock);
            _wolne--;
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
}

// Klasa SemaforFIFO z Zadania 2
public sealed class SemaforFIFO : ISemafor
{
    private readonly object _lock = new();
    private int _wolne;
    private long _nastepnyBilet = 0;
    private long _obslugiwany = 0;

    public SemaforFIFO(int poczatkowo) => _wolne = poczatkowo;

    public void P()
    {
        lock (_lock)
        {
            long mojBilet = _nastepnyBilet++;

            while (mojBilet != _obslugiwany || _wolne == 0)
            {
                Monitor.Wait(_lock);
            }

            _wolne--;
            _obslugiwany++;

            if (_wolne > 0)
                Monitor.PulseAll(_lock);
        }
    }

    public void V()
    {
        lock (_lock)
        {
            _wolne++;
            Monitor.PulseAll(_lock);
        }
    }
}