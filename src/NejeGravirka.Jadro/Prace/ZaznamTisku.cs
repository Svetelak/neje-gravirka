using static NejeGravirka.Jadro.Preklad;

namespace NejeGravirka.Jadro.Prace;

/// <summary>Jeden tisk v historii. U více motivů najednou jsou hodnoty prvního z nich.</summary>
public sealed record ZaznamTisku(DateTime Kdy, string Nazev, double SirkaMm, double VyskaMm, int Vykon, int DobaMs, int KrokRadku, string Vysledek, double TrvaniMs)
{
    public string Popis => F($"{Kdy:d. M. HH:mm}  {Nazev}\n{Vykon} % · {DobaMs} ms · {SirkaMm:0.0} × {VyskaMm:0.0} mm\n{TrvaniMs / 60000:0} min · {Vysledek}");
}
