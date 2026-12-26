using System.Text.Json.Serialization;

namespace MushTown.Shared;

// One keeper's stock (shops/{npc}.json, repo data): the ids its buy list sells.
public sealed class ShopData
{
    public int Npc { get; set; }
    public bool Direct { get; set; }
    public List<int> Stock { get; set; } = new();
    // Optional ETC currency item (0 = mesos; >0 e.g. 4310288 Gollux Coin) and per-item prices.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int CurrencyItemId { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int, long>? Prices { get; set; }

    public long PriceOf(int itemId, long fallback) =>
        Prices != null && Prices.TryGetValue(itemId, out long price) ? price : fallback;
}
