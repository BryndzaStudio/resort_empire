using System.Collections.Generic;
using UnityEngine;

// Chodníky na ostrove: hostia chodia po nich, nie rovno cez budovy.
// Body ležia v strede chodníka na obrázku lagoon (súradnice ostrova, ten stojí na (0, 0) so scale 1).
// Cesta = najbližší bod chodníka -> po chodníku najkratšou trasou -> odbočka k cieľu.
public static class IslandPath
{
    // Na krátku vzdialenosť (napr. posun v rade) ide hosť rovno.
    private const float DirectDistance = 3f;

    // Úseky chodníka. Rovnaký bod v dvoch úsekoch = križovatka.
    private static readonly Vector2[][] Lines =
    {
        // Lagoon coordinates in source pixels, including the bridge to the bungalows.
        new[]
        {
            MapPoint(1584, 1224),
            MapPoint(1538, 1185),
            MapPoint(1548, 1146),
            MapPoint(1629, 1088),
            MapPoint(1678, 1028),
            MapPoint(1675, 978),
            MapPoint(1646, 931),
            MapPoint(1570, 869),
            MapPoint(1621, 840),
            MapPoint(1728, 782),
            MapPoint(1768, 720),
            MapPoint(1761, 666),
            MapPoint(1715, 623),
            MapPoint(1624, 567),
            MapPoint(1590, 558),
            MapPoint(1467, 518),
            MapPoint(1376, 506),
            MapPoint(1230, 529),
            MapPoint(1170, 548),
            MapPoint(1115, 607),
            MapPoint(1065, 633),
            MapPoint(1048, 706),
            MapPoint(1064, 756),
            MapPoint(1128, 813),
            MapPoint(1232, 858),
            MapPoint(1320, 871),
            MapPoint(1455, 881),
            MapPoint(1570, 869)
        },
        new[]
        {
            MapPoint(1624, 567),
            MapPoint(1654, 537),
            MapPoint(1697, 509),
            MapPoint(1750, 494)
        },
        new[]
        {
            MapPoint(1548, 1146),
            MapPoint(1477, 1113),
            MapPoint(1420, 1140)
        },
        new[]
        {
            MapPoint(1675, 978),
            MapPoint(1784, 984),
            MapPoint(1900, 970)
        },
        new[]
        {
            MapPoint(1065, 633),
            MapPoint(1003, 620),
            MapPoint(910, 679)
        },
        new[]
        {
            MapPoint(1320, 871),
            MapPoint(1330, 820)
        }
    };

    private static Vector2 MapPoint(float x, float y)
    {
        return new Vector2((x - 1344f) / 60f, (756f - y) / 60f);
    }

    private static readonly List<Vector2> nodes = new List<Vector2>();
    private static readonly List<Vector2Int> edges = new List<Vector2Int>();
    private static readonly float[,] distance; // najkratšia vzdialenosť po chodníku medzi bodmi
    private static readonly int[,] next;       // ďalší bod na najkratšej ceste

    // Najkratšie cesty medzi všetkými bodmi sa spočítajú len raz (Floyd-Warshall).
    static IslandPath()
    {
        foreach (Vector2[] line in Lines)
        {
            for (int i = 1; i < line.Length; i++)
            {
                edges.Add(new Vector2Int(NodeIndex(line[i - 1]), NodeIndex(line[i])));
            }
        }

        int count = nodes.Count;
        distance = new float[count, count];
        next = new int[count, count];
        for (int i = 0; i < count; i++)
        {
            for (int j = 0; j < count; j++)
            {
                distance[i, j] = i == j ? 0f : float.PositiveInfinity;
                next[i, j] = j;
            }
        }

        foreach (Vector2Int edge in edges)
        {
            float length = Vector2.Distance(nodes[edge.x], nodes[edge.y]);
            distance[edge.x, edge.y] = length;
            distance[edge.y, edge.x] = length;
        }

        for (int k = 0; k < count; k++)
        {
            for (int i = 0; i < count; i++)
            {
                for (int j = 0; j < count; j++)
                {
                    if (distance[i, k] + distance[k, j] >= distance[i, j]) continue;
                    distance[i, j] = distance[i, k] + distance[k, j];
                    next[i, j] = next[i, k];
                }
            }
        }
    }

    // Body, po ktorých má hosť prejsť z from do to (posledný je vždy to).
    public static Vector3[] FindRoute(Vector3 from, Vector3 to)
    {
        Vector2 entry = ClosestPoint(from, out Vector2Int entryEdge);
        Vector2 exit = ClosestPoint(to, out Vector2Int exitEdge);

        bool close = Vector2.Distance(from, to) <= DirectDistance;
        bool sameSpot = Vector2.Distance(entry, exit) < 1f; // hosť už je na odbočke k cieľu
        if (close || sameSpot)
        {
            return new[] { to };
        }

        var route = new List<Vector3> { ToWorld(entry, to.z) };
        if (entryEdge != exitEdge)
        {
            // Z úseku sa dá ísť na obe strany, vyberie sa kratšia možnosť.
            float best = float.PositiveInfinity;
            int start = 0;
            int end = 0;
            foreach (int a in new[] { entryEdge.x, entryEdge.y })
            {
                foreach (int b in new[] { exitEdge.x, exitEdge.y })
                {
                    float length = Vector2.Distance(entry, nodes[a]) + distance[a, b] + Vector2.Distance(nodes[b], exit);
                    if (length >= best) continue;
                    best = length;
                    start = a;
                    end = b;
                }
            }

            for (int node = start; node != end; node = next[node, end])
            {
                route.Add(ToWorld(nodes[node], to.z));
            }
            route.Add(ToWorld(nodes[end], to.z));
        }

        route.Add(ToWorld(exit, to.z));
        route.Add(to);
        return route.ToArray();
    }

    // Najbližší bod na chodníku a úsek, na ktorom leží.
    private static Vector2 ClosestPoint(Vector2 position, out Vector2Int edge)
    {
        Vector2 result = position;
        edge = default;
        float best = float.PositiveInfinity;
        foreach (Vector2Int candidate in edges)
        {
            Vector2 a = nodes[candidate.x];
            Vector2 ab = nodes[candidate.y] - a;
            float t = Mathf.Clamp01(Vector2.Dot(position - a, ab) / ab.sqrMagnitude);
            Vector2 point = a + ab * t;
            float sqr = (position - point).sqrMagnitude;
            if (sqr >= best) continue;
            best = sqr;
            result = point;
            edge = candidate;
        }
        return result;
    }

    private static int NodeIndex(Vector2 point)
    {
        int index = nodes.IndexOf(point);
        if (index >= 0) return index;
        nodes.Add(point);
        return nodes.Count - 1;
    }

    private static Vector3 ToWorld(Vector2 point, float z)
    {
        return new Vector3(point.x, point.y, z);
    }
}
