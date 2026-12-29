using NejeGravirka.Jadro.Protokol;
using static NejeGravirka.Jadro.Preklad;

namespace NejeGravirka.Jadro.Prace;

/// <summary>Obdélník v bodech plochy.</summary>
public readonly record struct Vymera(int X, int Y, int Sirka, int Vyska)
{
    public int Pravy => X + Sirka;
    public int Dolni => Y + Vyska;
}

/// <summary>Místo tisku, které uživatel ukázal světlem laseru přímo na materiálu.</summary>
public sealed record Zamereni
{
    private const int N = PrikazyKz.VelikostPlochy;

    private Zamereni(Vymera oblast, bool jeMaterial) => (Oblast, JeMaterial) = (oblast, jeMaterial);

    public Vymera Oblast { get; }

    /// <summary>false = známe jen střed tisku, ne rozměr materiálu.</summary>
    public bool JeMaterial { get; }

    /// <summary>Bod, na který svítí laser; vždy na ploše.</summary>
    public static Vymera Znacka(int x, int y) =>
        new(Math.Clamp(x, 0, N - 1), Math.Clamp(y, 0, N - 1), 1, 1);

    public static Zamereni NaStred(Vymera znacka) => new(znacka, false);

    public static Zamereni ZRohu(Vymera levyHorni, Vymera pravyDolni)
    {
        if (pravyDolni.X <= levyHorni.X || pravyDolni.Y <= levyHorni.Y)
            throw new ArgumentException(T("Pravý dolní roh musí ležet vpravo a níž než levý horní."));
        return new(new(levyHorni.X, levyHorni.Y, pravyDolni.Pravy - levyHorni.X, pravyDolni.Dolni - levyHorni.Y), true);
    }

    /// <summary>Poloha motivu se středem v zaměřeném místě, případně posunutá, aby nepřesáhl plochu.</summary>
    /// <returns>Presne = motiv se vešel do materiálu a nemusel se posunout.</returns>
    public (int X, int Y, bool Presne) Umisti(int sirka, int vyska)
    {
        int Na(int zacatek, int delka, int motiv) => (int)Math.Floor(zacatek + (delka - motiv) / 2.0);
        var (x, y) = (Na(Oblast.X, Oblast.Sirka, sirka), Na(Oblast.Y, Oblast.Vyska, vyska));
        var (naX, naY) = (Math.Clamp(x, 0, N - sirka), Math.Clamp(y, 0, N - vyska));
        var vejdeSe = !JeMaterial || (sirka <= Oblast.Sirka && vyska <= Oblast.Vyska);
        return (naX, naY, vejdeSe && (naX, naY) == (x, y));
    }

    /// <summary>Šířka, při které se motiv s daným poměrem stran vejde do materiálu; nikdy nezvětšuje.</summary>
    public int OmezSirku(int sirka, double vyskaKuSirce) =>
        JeMaterial ? Math.Min(sirka, Math.Min(Oblast.Sirka, (int)Math.Floor(Oblast.Vyska / vyskaKuSirce))) : sirka;
}
