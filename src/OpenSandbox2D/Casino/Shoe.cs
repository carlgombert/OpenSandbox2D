namespace OpenSandbox2D.Casino;

public sealed class Shoe
{
    private readonly List<Card> _cards = new();
    private readonly Random _rng;
    private int _index;

    public int Remaining => _cards.Count - _index;

    public Shoe(int decks, Random? rng = null)
    {
        if (decks < 1)
            throw new ArgumentOutOfRangeException(nameof(decks));
        _rng = rng ?? new Random();
        for (var d = 0; d < decks; d++)
        {
            for (var suit = 0; suit < 4; suit++)
            {
                for (var rank = 1; rank <= 13; rank++)
                    _cards.Add(new Card(rank, suit));
            }
        }

        Shuffle();
    }

    /// <summary>Test helper: fixed order, dealt from the front.</summary>
    public static Shoe FromCards(IEnumerable<Card> cards)
    {
        var shoe = new Shoe(1, new Random(0));
        shoe._cards.Clear();
        shoe._cards.AddRange(cards);
        shoe._index = 0;
        return shoe;
    }

    public void Shuffle()
    {
        for (var i = _cards.Count - 1; i > 0; i--)
        {
            var j = _rng.Next(i + 1);
            (_cards[i], _cards[j]) = (_cards[j], _cards[i]);
        }

        _index = 0;
    }

    public Card Draw()
    {
        if (Remaining <= 0)
            Shuffle();
        return _cards[_index++];
    }
}
