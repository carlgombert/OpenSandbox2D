namespace OpenSandbox2D.Core;

/// <summary>The player sat in the barber's chair or stepped into the fitting booth (content/data/look_shops.json).</summary>
public readonly record struct LookShopRequest(string ShopId, int PlayerId);
