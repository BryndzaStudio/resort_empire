using System;
using System.Collections.Generic;
using UnityEngine;

// BRYN-51: Uložený priebeh rozbehnutej vlny. Ukladá sa spolu so stavom hry (GameState.wave),
// aby po vypnutí a zapnutí hry vlna pokračovala tam, kde skončila.
// Hostia, ktorí boli ešte na lodi alebo na móle, sa neukladajú: loď ich po načítaní privezie znova
// (s rovnakými potrebami z plánu vlny).
[Serializable]
public class WaveSnapshot
{
    public bool running;          // bola rozbehnutá vlna
    public bool carriesVip;       // BRYN-147: fixed at departure, even if a VIP is accepted later
    public int waveGuests;        // koľko hostí vlna má
    public int arrivedGuests;     // koľko z nich už došlo na ostrov
    public int servedGuests;      // koľko z nich už bolo úplne vybavených
    public float elapsedSeconds;  // koľko herného času vlna beží (bez času, keď bola hra zatvorená)
    public List<NeedList> plan = new List<NeedList>();        // plán potrieb vlny (BRYN-47)
    public List<SavedGuest> guests = new List<SavedGuest>();  // hostia na ostrove
    public List<DepartingGuest> unhappyGuests = new List<DepartingGuest>(); // vybavení, ale nespokojní (BRYN-85)

    // BRYN-56/57: Sudden rush. Starý save ich nemá = žiadny rush (0 / false).
    public int extraGuests;          // hostia navyše mimo plánu, už zarátaní vo waveGuests
    public int extraArrived;         // z nich už na ostrove (sú medzi guests ako bežní hostia)
    public bool rushDone;            // rush tejto vlny už prebehol alebo bol preskočený
    public BuildingType rushTarget;  // cieľ rushu (pre hostí navyše, ktorí ešte nedošli)
}

// Potreby jedného hosťa. JsonUtility nevie uložiť zoznam zoznamov, preto tento obal.
[Serializable]
public class NeedList
{
    public List<GuestNeed> needs = new List<GuestNeed>();
}

// Jeden hosť, ktorý už bol na ostrove.
[Serializable]
public class SavedGuest
{
    public List<GuestNeed> needs = new List<GuestNeed>();
    public int needIndex;          // ktorú potrebu práve rieši (BRYN-45)
    public Vector2 position;
    public string spriteName;
    public bool serving;           // práve sa obsluhuje v budove
    public float serviceProgress;  // postup obsluhy 0 až 1
    public float waitedSeconds;    // ako dlho už čaká na aktuálnu potrebu (spokojnosť, BRYN-81)
    public float satisfactionSum;  // spokojnosť z už vybavených potrieb (BRYN-85)
    public int satisfactionCount;

    // Poradie pri obnove: najprv obsluhovaní (obsadia miesta), potom tí, čo idú do budovy,
    // potom rad v pôvodnom poradí a nakoniec hostia bez budovy.
    public int order;
    public const int OrderServing = -2;
    public const int OrderEntering = -1;
    public const int OrderNoBuilding = 1000;
}
