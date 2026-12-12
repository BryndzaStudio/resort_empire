
using System;
using System.Collections.Generic;

[Serializable]
public class GuestState
{
    public int id;

    // BRYN-45: potreby hosťa v poradí, v akom sa vybavujú. need je práve riešená potreba.
    public List<GuestNeed> needs = new List<GuestNeed>();
    public GuestNeed need;
    private int needIndex;

    // BRYN-81: kedy hosť došiel na ostrov (koniec móla), Time.time.
    // BRYN-51: po obnove uloženej vlny môže byť aj záporný (hosť prišiel ešte pred spustením hry),
    // preto sa príchod zisťuje cez HasArrived, nie porovnaním s nulou.
    private const float NotArrived = float.MinValue;
    public float arrivedAt = NotArrived;
    public bool HasArrived => arrivedAt > NotArrived;

    // Spokojnosť hosťa = priemer zo všetkých jeho potrieb (0 až 100 %). Zapisuje ju WaveRating.
    public float satisfactionSum;
    public int satisfactionCount;
    public float AverageSatisfaction => satisfactionCount > 0 ? satisfactionSum / satisfactionCount : 100f;

    public GuestState(int id, GuestNeed need)
    {
        this.id = id;
        this.need = need;
        needs.Add(need);
    }

    // BRYN-45: hosť s viacerými potrebami. Začína prvou.
    public GuestState(int id, List<GuestNeed> needs) : this(id, needs[0])
    {
        this.needs = needs;
    }

    // BRYN-51: obnovenie hosťa z uloženej vlny. Pokračuje potrebou s indexom needIndex.
    public GuestState(int id, List<GuestNeed> needs, int needIndex) : this(id, needs)
    {
        this.needIndex = Math.Clamp(needIndex, 0, needs.Count - 1);
        need = needs[this.needIndex];
    }

    // Ktorú potrebu hosť práve rieši (kvôli uloženiu vlny).
    public int NeedIndex => needIndex;

    // BRYN-45: posunie hosťa na ďalšiu potrebu. Vráti false, ak už žiadna nie je (hosť je vybavený úplne).
    public bool NextNeed()
    {
        if (needIndex + 1 >= needs.Count)
        {
            return false;
        }

        needIndex++;
        need = needs[needIndex];
        return true;
    }
}
