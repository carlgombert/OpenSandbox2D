namespace FreeTown.Casino;

public sealed class BlackjackHand
{
    private readonly List<Card> _cards = new();

    public IReadOnlyList<Card> Cards => _cards;

    public void Clear() => _cards.Clear();

    public void Add(Card card) => _cards.Add(card);

    public int SoftTotal
    {
        get
        {
            var total = 0;
            var aces = 0;
            foreach (var c in _cards)
            {
                if (c.Rank == 1)
                {
                    aces++;
                    total += 1;
                }
                else
                {
                    total += c.BlackjackPip;
                }
            }

            while (aces > 0 && total + 10 <= 21)
            {
                total += 10;
                aces--;
            }

            return total;
        }
    }

    public bool IsBlackjack => _cards.Count == 2 && SoftTotal == 21;

    public bool IsBust => SoftTotal > 21;

    public string Format() => string.Join(" ", _cards.Select(c => c.ToString()));
}
