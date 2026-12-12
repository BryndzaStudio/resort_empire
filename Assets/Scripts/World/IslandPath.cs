using System.Collections.Generic;
using UnityEngine;

// Chodníky na ostrove: hostia chodia po nich, nie rovno cez budovy.
// Body ležia v strede chodníka na obrázku island_base (súradnice ostrova, ten stojí na (0, 0) so scale 1).
// Cesta = najbližší bod chodníka -> po chodníku najkratšou trasou -> odbočka k cieľu.
public static class IslandPath
{
    // Na krátku vzdialenosť (napr. posun v rade) ide hosť rovno.
    private const float DirectDistance = 3f;

    // Úseky chodníka. Rovnaký bod v dvoch úsekoch = križovatka.
    private static readonly Vector2[][] Lines =
    {
        // Hlavný chodník: od móla okolo recepcie, popred reštauráciu a bazén po križovatku.
        new[]
        {
            new Vector2(-10.13f, -5.85f), new Vector2(-8.95f, -4.75f), new Vector2(-8f, -3.8f),
            new Vector2(-7.77f, -2.98f), new Vector2(-8.21f, -2.32f), new Vector2(-9.24f, -1.58f),
            new Vector2(-10.42f, -0.85f), new Vector2(-11.08f, 0.11f), new Vector2(-10.94f, 0.92f),
            new Vector2(-10.2f, 1.73f), new Vector2(-8.95f, 2.32f), new Vector2(-6.9f, 2.4f),
            new Vector2(-5.27f, 2.86f), new Vector2(-3.06f, 3.16f), new Vector2(-0.85f, 3.4f),
            new Vector2(1.65f, 2.91f), new Vector2(3.86f, 2.51f), new Vector2(6.07f, 2.13f),
            new Vector2(7.1f, 2.17f)
        },
        // Východná vetva.
        new[]
        {
            new Vector2(7.1f, 2.17f), new Vector2(8.13f, 2.91f), new Vector2(9.6f, 3.42f),
            new Vector2(11.22f, 3.64f), new Vector2(13f, 3.67f)
        },
        // Južná vetva a odbočka popred bungalovy.
        new[]
        {
            new Vector2(7.1f, 2.17f), new Vector2(7.98f, 1.36f), new Vector2(8.71f, 0.33f),
            new Vector2(9.08f, -0.85f), new Vector2(9.23f, -2.32f), new Vector2(9.75f, -2.98f),
            new Vector2(10.48f, -3.5f), new Vector2(15f, -6.6f), new Vector2(19.3f, -6.7f)
        },
        // Odbočka z južnej vetvy ku schodom beach baru.
        new[]
        {
            new Vector2(9.08f, -0.85f), new Vector2(7.4f, -1f), new Vector2(5.3f, -1.3f)
        }
    };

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
