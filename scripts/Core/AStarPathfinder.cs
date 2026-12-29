using System.Collections.Generic;
using Godot;
using SpaceshipSurvival2D.Data;

namespace SpaceshipSurvival2D.Core;

/// <summary>
/// Godot-native AStarGrid2D pathfinder configured for the 46x34 top-down spaceship deck.
/// Prefers central spine corridors over walking through rooms.
/// </summary>
public sealed class AStarPathfinder
{
    private readonly AStarGrid2D _astar = new();

    public AStarPathfinder()
    {
        _astar.Region = new Rect2I(0, 0, ShipBlueprint.MapWidth, ShipBlueprint.MapHeight);
        _astar.CellSize = new Vector2(ShipBlueprint.TileSize, ShipBlueprint.TileSize);
        _astar.DiagonalMode = AStarGrid2D.DiagonalModeEnum.Never;
        _astar.DefaultComputeHeuristic = AStarGrid2D.Heuristic.Manhattan;
        _astar.DefaultEstimateHeuristic = AStarGrid2D.Heuristic.Manhattan;
        _astar.Update();
    }

    public void RebuildFromGrid(ShipTile[,] grid)
    {
        _astar.Update();
        for (int x = 0; x < ShipBlueprint.MapWidth; x++)
        {
            for (int y = 0; y < ShipBlueprint.MapHeight; y++)
            {
                var pt = new Vector2I(x, y);
                bool walkable = ShipBlueprint.IsWalkable(grid, x, y);
                _astar.SetPointSolid(pt, !walkable);
                if (walkable)
                {
                    float weight = grid[x, y].Kind switch
                    {
                        TileKind.Corridor => 0.90f,
                        TileKind.Door => 1.05f,
                        _ => 1.0f
                    };
                    _astar.SetPointWeightScale(pt, weight);
                }
            }
        }
    }

    public List<Vector2I> FindPath(Vector2I start, Vector2I goal)
    {
        var result = new List<Vector2I>();
        start = Clamp(start);
        goal = Clamp(goal);
        if (start == goal) return result;
        if (_astar.IsPointSolid(goal)) return result;

        var raw = _astar.GetIdPath(start, goal);
        // Skip index 0 (the current tile)
        for (int i = 1; i < raw.Count; i++)
        {
            result.Add(raw[i]);
        }
        return result;
    }

    private static Vector2I Clamp(Vector2I p) => new(
        Mathf.Clamp(p.X, 0, ShipBlueprint.MapWidth - 1),
        Mathf.Clamp(p.Y, 0, ShipBlueprint.MapHeight - 1)
    );
}
