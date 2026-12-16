namespace OpenSandbox2D.Casino;

public readonly struct Card
{
    public int Rank { get; } // 1=Ace .. 13=King
    public int Suit { get; } // 0..3

    public Card(int rank, int suit)
    {
        if (rank is < 1 or > 13)
            throw new ArgumentOutOfRangeException(nameof(rank));
        if (suit is < 0 or > 3)
            throw new ArgumentOutOfRangeException(nameof(suit));
        Rank = rank;
        Suit = suit;
    }

    public int BlackjackPip => Rank >= 10 ? 10 : Rank;

    public string RankLabel => Rank switch
    {
        1 => "A",
        11 => "J",
        12 => "Q",
        13 => "K",
        _ => Rank.ToString()
    };

    public string SuitLabel => Suit switch
    {
        0 => "S",
        1 => "H",
        2 => "D",
        _ => "C"
    };

    public override string ToString() => $"{RankLabel}{SuitLabel}";
}
