namespace OpenSandbox2D.Dialogue;

public interface IDialogueContext
{
    bool HasItem(string itemId, int minCount = 1);
    bool HasFlag(string flag);
    int GetStat(string statId);
    void GiveItem(string itemId, int amount = 1);
    bool TryTakeItem(string itemId, int amount = 1);
    void SetFlag(string flag);
    void ClearFlag(string flag) { }
    void SetStat(string statId, int value) { }
    int Cash => 0;
    bool TrySpendCash(int amount) => false;
    void AddCash(int amount) { }
    string CurrentMap => "";
}
