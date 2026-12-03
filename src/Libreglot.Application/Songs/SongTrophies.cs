namespace Libreglot.Application.Songs;

public enum SongTrophy
{
    None,
    Bronze,
    Silver,
    Gold,
    Platinum
}

/// <summary>Trophies for a whole pass through a song, by its score: every line counts, mistakes and skipped lines lower it.</summary>
public static class SongTrophies
{
    public const int Bronze = 60;
    public const int Silver = 80;
    public const int Gold = 90;
    public const int Platinum = 100;

    public static SongTrophy For(int? score) => score switch
    {
        null => SongTrophy.None,
        >= Platinum => SongTrophy.Platinum,
        >= Gold => SongTrophy.Gold,
        >= Silver => SongTrophy.Silver,
        >= Bronze => SongTrophy.Bronze,
        _ => SongTrophy.None
    };

    /// <summary>Score needed for the trophy after this one; null at platinum.</summary>
    public static int? Next(SongTrophy trophy) => trophy switch
    {
        SongTrophy.None => Bronze,
        SongTrophy.Bronze => Silver,
        SongTrophy.Silver => Gold,
        SongTrophy.Gold => Platinum,
        _ => null
    };

    public static string Name(SongTrophy trophy) => trophy switch
    {
        SongTrophy.Bronze => "Bronce",
        SongTrophy.Silver => "Plata",
        SongTrophy.Gold => "Oro",
        SongTrophy.Platinum => "Platino",
        _ => "Sin trofeo"
    };
}
