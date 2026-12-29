using System.Collections.ObjectModel;
using System.IO;
using System.Media;
using NejeGravirka.App.Ovladani;
using NejeGravirka.Jadro;
using NejeGravirka.Jadro.Obraz;
using NejeGravirka.Jadro.Prace;
using NejeGravirka.Jadro.Protokol;
using NejeGravirka.Jadro.Zarizeni;
using static NejeGravirka.Jadro.Preklad;

namespace NejeGravirka.App.ViewModely;

/// <summary>Které panely jsou rozbalené.</summary>
public sealed class Panely
{
    public bool Motivy { get; set; }
    public bool Prevod { get; set; } = true;
    public bool Mrizka { get; set; }
    public bool Podlozka { get; set; }
    public bool Gravirka { get; set; } = true;
    public bool Material { get; set; }
    public bool Navazani { get; set; }
    public bool Historie { get; set; }
}

public sealed record Nastaveni(string? Material, int Vykon, int DobaMs, int KrokRadku, ZpusobPrevodu Zpusob, bool Zvuk, Panely? Panely, bool Anglicky = false);

// Zapamatované nastavení, jazyk, historie tisků a zvuk.
public sealed partial class HlavniViewModel
{
    private const int MaxHistorie = 100;
    private readonly SouborJson<Nastaveni> _souborNastaveni;
    private readonly SouborJson<List<ZaznamTisku>> _souborHistorie;
    private bool _tiskZapsan = true;
    /// <summary>Nenačtený soubor se nesmí přepsat prázdným.</summary>
    private bool _lzeUlozitNastaveni = true, _lzeUlozitHistorii = true;

    public Panely Panely { get; private set; } = new();
    public bool Zvuk { get; set; } = true;

    public ObservableCollection<ZaznamTisku> Historie { get; } = [];
    private ZaznamTisku? _vybranyTisk;
    public ZaznamTisku? VybranyTisk { get => _vybranyTisk; set => Nastav(ref _vybranyTisk, value); }
    public Prikaz PouzitZHistoriePrikaz { get; }

    public Prikaz PrepnoutJazykPrikaz { get; }
    /// <summary>Název druhého jazyka v něm samém, aby ho poznal i ten, kdo současnému nerozumí.</summary>
    public string TextJazyka => Preklad.Anglicky ? "Čeština" : "English";

    private void PrepniJazyk()
    {
        Jazyk.Instance.Anglicky = !Preklad.Anglicky;
        foreach (var v in new Volba[][] { Zpusoby, Kvality, RychlostiSimulace }.SelectMany(v => v)) v.ObnovNazev();
        ObnovZarizeni();
        // Material se o změně názvu ozvat neumí, seznam se proto naplní znovu.
        var (vybrany, materialy) = (_material, Materialy.ToList());
        Materialy.Clear();
        foreach (var m in materialy) Materialy.Add(m);
        _material = vybrany;
        Oznam(""); // texty jsou skoro ve všech vlastnostech
        UlozNastaveni();
    }

    private void NactiNastaveni()
    {
        try { foreach (var z in _souborHistorie.Nacti() ?? []) Historie.Add(z); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _lzeUlozitHistorii = false;
            Chyba = F($"Historii se nepodařilo načíst, nové tisky se do ní teď neuloží: {e.Message}");
        }
        try
        {
            if (_souborNastaveni.Nacti() is not { } n) return;
            Panely = n.Panely ?? new();
            Zvuk = n.Zvuk;
            Jazyk.Instance.Anglicky = n.Anglicky;
            _kvalita = Kvality.FirstOrDefault(k => k.Hodnota == n.KrokRadku) ?? Kvality[0];
            _zpusob = Zpusoby.FirstOrDefault(z => z.Hodnota == n.Zpusob) ?? Zpusoby[0];
            // Ručně upravený soubor nesmí nastavit hodnotu mimo rozsah.
            _vykon = Math.Clamp(n.Vykon, 1, 100);
            _dobaMs = Math.Clamp(n.DobaMs, 1, 100);
            _material = Materialy.FirstOrDefault(m => m.Nazev == n.Material && m.Vykon == _vykon && m.DobaMs == _dobaMs);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _lzeUlozitNastaveni = false;
            Chyba = F($"Nastavení se nepodařilo načíst: {e.Message}");
        }
    }

    /// <summary>Kvůli nastavení se nesmí zastavit pálení ani zavření okna, chyba zápisu se proto přejde.</summary>
    private void UlozNastaveni()
    {
        if (!_lzeUlozitNastaveni) return;
        try { _souborNastaveni.Uloz(new(Material?.Nazev, Vykon, DobaMs, Kvalita.Hodnota, Zpusob.Hodnota, Zvuk, Panely, Preklad.Anglicky)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private void PriKonciPrace(StavPrace stav)
    {
        if (_tiskZapsan || stav is not (StavPrace.Dokonceno or StavPrace.Zastaveno or StavPrace.Chyba)) return;
        _tiskZapsan = true;
        if (Zvuk) (stav == StavPrace.Dokonceno ? SystemSounds.Asterisk : SystemSounds.Hand).Play();
        // Simulátor by historii jen zaplnil.
        if (!JeSimulator) ZapisDoHistorie(stav);
    }

    private void ZapisDoHistorie(StavPrace stav)
    {
        if (Bitmapa is not { } b || _plan is null) return;
        var p = _plan.Casti[0].Parametry;
        var kde = _radek is { } r ? F($" v {r * PrikazyKz.MmNaBod:0.0} mm") : "";
        var nazev = _slozeni is null ? NazevMotivu : string.Join(" + ", Vrstvy.Select(v => v.Motiv.Nazev).Concat(_bitmapa is null ? [] : [NazevMotivu]));
        Historie.Insert(0, new(DateTime.Now, nazev, b.Sirka * PrikazyKz.MmNaBod, b.Vyska * PrikazyKz.MmNaBod, p.Vykon, p.DobaMs, Kvalita.Hodnota,
            stav switch { StavPrace.Dokonceno => T("hotovo"), StavPrace.Zastaveno => T("zastaveno") + kde, _ => T("chyba") + kde }, _trvaniMs));
        while (Historie.Count > MaxHistorie) Historie.RemoveAt(Historie.Count - 1);
        if (!_lzeUlozitHistorii) return;
        try { _souborHistorie.Uloz([.. Historie]); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private void PouzijZHistorie()
    {
        var z = VybranyTisk!;
        Vykon = Math.Clamp(z.Vykon, 1, 100);
        DobaMs = Math.Clamp(z.DobaMs, 1, 100);
        Kvalita = Kvality.FirstOrDefault(k => k.Hodnota == z.KrokRadku) ?? Kvality[0];
    }
}
