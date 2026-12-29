using NejeGravirka.Jadro.Obraz;
using NejeGravirka.Jadro.Protokol;
using static NejeGravirka.Jadro.Preklad;

namespace NejeGravirka.Jadro.Prace;

public sealed record Policko(int X, int Y, int Velikost, int Vykon, int DobaMs);

/// <summary>Políčka s různým výkonem (řádky) a dobou pálení (sloupce) pro nalezení hodnot materiálu.</summary>
public sealed class TestovaciMrizka
{
    private const int Meritko = 5;
    private const int Mezera = 13;
    private const int Odsazeni = 8;
    // Na dřevě ověřeně čitelné; silnější pálení drobné tvary slévá.
    private static readonly ParametryPaleni ParametryPopisku = new(10, 25);

    private TestovaciMrizka(PlanPrace plan, IReadOnlyList<Policko> policka) => (Plan, Policka) = (plan, policka);

    public PlanPrace Plan { get; }
    public IReadOnlyList<Policko> Policka { get; }

    public static TestovaciMrizka Vytvor(IReadOnlyList<int> vykony, IReadOnlyList<int> doby, int velikost)
    {
        if (vykony.Count == 0 || doby.Count == 0) throw new ArgumentException(T("Zadej aspoň jeden výkon a jednu dobu pálení."));
        foreach (var v in vykony) new ParametryPaleni(1, v).Over();
        foreach (var d in doby) new ParametryPaleni(d, 1).Over();

        var levy = vykony.Max(v => Cislice.SirkaTextu($"{v}%", Meritko)) + Odsazeni;
        var horni = Cislice.VyskaTextu(Meritko) + Odsazeni;
        // Popisek může být širší než malé políčko.
        var krokX = Math.Max(velikost, doby.Max(d => Cislice.SirkaTextu(d.ToString(), Meritko))) + Mezera;
        var krokY = Math.Max(velikost, Cislice.VyskaTextu(Meritko)) + Mezera;
        var sirka = levy + doby.Count * krokX - Mezera;
        var vyska = horni + vykony.Count * krokY - Mezera;
        if (sirka > PrikazyKz.VelikostPlochy || vyska > PrikazyKz.VelikostPlochy)
            throw new ArgumentException(T("Mřížka se nevejde na plochu. Zmenši políčka nebo jejich počet."));

        var popisky = new bool[sirka * vyska];
        // Jednotka v rohu platí pro celý řádek; „ms“ u každého čísla by se nad malé políčko nevešlo.
        Cislice.Napis(popisky, sirka, 0, 0, "ms", Meritko);
        for (var s = 0; s < doby.Count; s++)
            Cislice.Napis(popisky, sirka, levy + s * krokX, 0, doby[s].ToString(), Meritko);
        for (var r = 0; r < vykony.Count; r++)
            Cislice.Napis(popisky, sirka, 0, horni + r * krokY + (krokY - Mezera - Cislice.VyskaTextu(Meritko)) / 2, $"{vykony[r]}%", Meritko);

        List<Policko> policka = [];
        for (var r = 0; r < vykony.Count; r++)
            for (var s = 0; s < doby.Count; s++)
                policka.Add(new(levy + s * krokX, horni + r * krokY + (krokY - Mezera - velikost) / 2, velikost, vykony[r], doby[s]));

        var plne = new BitmapaPaleni(velikost, velikost, [.. Enumerable.Repeat(true, velikost * velikost)]);
        List<CastPrace> casti = [new(new BitmapaPaleni(sirka, vyska, popisky), 0, 0, ParametryPopisku)];
        // Od nejslabšího, aby šlo práci zastavit, jakmile jsou políčka příliš tmavá.
        casti.AddRange(policka.OrderBy(p => p.Vykon * p.DobaMs).ThenBy(p => p.Vykon)
            .Select(p => new CastPrace(plne, p.X, p.Y, new(p.DobaMs, p.Vykon))));
        return new(new PlanPrace(sirka, vyska, casti), policka);
    }

    public Policko? NaBode(int x, int y) =>
        Policka.FirstOrDefault(p => x >= p.X && x < p.X + p.Velikost && y >= p.Y && y < p.Y + p.Velikost);
}
