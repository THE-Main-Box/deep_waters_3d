using System.Collections.Generic;
using UnityEngine;

/// <summary>Uma amostra por célula global e duas filas por idade para expiração sem varrer o mapa.</summary>
public sealed class SonarGrid
{
    private readonly Dictionary<Vector3Int, LinkedListNode<SonarPoint>> cells = new();
    private readonly LinkedList<SonarPoint> fixedPoints = new(), movingPoints = new();
    private readonly Stack<LinkedListNode<SonarPoint>> free = new();
    private float size;

    /// <summary>Número de células ocupadas.</summary>
    public int Count => cells.Count;
    /// <summary>Muda somente quando o conteúdo da memória muda.</summary>
    public int Version { get; private set; }
    /// <summary>Amostras globais, para leitura sem alterar a memória durante a enumeração.</summary>
    public IEnumerable<SonarPoint> Points
    {
        get
        {
            foreach (var node in cells.Values) yield return node.Value;
        }
    }

    internal Dictionary<Vector3Int, LinkedListNode<SonarPoint>>.ValueCollection Nodes => cells.Values;

    private Vector3Int Key(Vector3 position) => Vector3Int.FloorToInt(position / size);

    /// <summary>Aplica dimensões e expira os pontos antes de inserir as amostras do frame.</summary>
    public void Update(SonarData data, float now)
    {
        if (size != data.CellSize)
        {
            Clear();
            size = data.CellSize;
        }
        Expire(fixedPoints, now - data.StaticPointLifetime);
        Expire(movingPoints, now - data.DynamicPointLifetime);
        while (Count > data.MaxPoints) Evict();
    }

    private void Expire(LinkedList<SonarPoint> queue, float cutoff)
    {
        while (queue.First != null && queue.First.Value.DetectionTime <= cutoff)
            Remove(queue.First);
    }

    private void Evict()
    {
        var a = fixedPoints.First;
        var b = movingPoints.First;
        Remove(b == null || a != null && a.Value.DetectionTime <= b.Value.DetectionTime ? a : b);
    }

    private void Remove(LinkedListNode<SonarPoint> node)
    {
        cells.Remove(Key(node.Value.Position));
        node.List.Remove(node);
        free.Push(node);
        Version++;
    }

    /// <summary>Insere em ordem cronológica. A capacidade cheia descarta o eco mais antigo.</summary>
    public void Store(SonarPoint point, SonarData data)
    {
        if (size != data.CellSize) Update(data, point.DetectionTime);
        var key = Key(point.Position);
        if (cells.TryGetValue(key, out var node))
        {
            if (!data.RefreshExistingPoints) return;
            // A renovação da mesma célula não apaga um eco já conhecido.
            if (node.Value.SourceId.Equals(point.SourceId))
                point.RevealDelay = Mathf.Min(point.RevealDelay, Mathf.Max(0,node.Value.VisibleFrom-point.DetectionTime));
            node.List.Remove(node);
        }
        else
        {
            if (Count >= data.MaxPoints) Evict();
            node = free.Count > 0 ? free.Pop() : new LinkedListNode<SonarPoint>(default);
            cells.Add(key, node);
        }
        node.Value = point;
        (point.Dynamic ? movingPoints : fixedPoints).AddLast(node);
        Version++;
    }

    /// <summary>Descarta os ecos e reaproveita os nós no próximo ping.</summary>
    public void Clear()
    {
        if (Count == 0) return;
        foreach (var node in cells.Values) free.Push(node);
        cells.Clear();
        fixedPoints.Clear();
        movingPoints.Clear();
        Version++;
    }
}
