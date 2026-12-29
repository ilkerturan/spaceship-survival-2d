using System.Collections.Generic;
using Godot;

namespace SpaceshipSurvival2D.Data;

public static class ShipBlueprint
{
    public const int MapWidth = 46;
    public const int MapHeight = 34;
    public const int TileSize = 32;

    public const int CorridorYTop = 16;
    public const int CorridorYBottom = 17;
    public const int CorridorXMin = 9;
    public const int CorridorXMax = 37;

    private static List<Vector2I> MakeBayWorkSpots(Rect2I bounds)
    {
        var spots = new List<Vector2I>();
        int midX = bounds.Position.X + bounds.Size.X / 2;
        for (int row = bounds.Position.Y + 1; row < bounds.End.Y - 1; row += 2)
        {
            spots.Add(new Vector2I(midX - 1, row));
            spots.Add(new Vector2I(midX + 1, row));
        }
        spots.Add(new Vector2I(midX, bounds.Position.Y + bounds.Size.Y / 2));
        return spots;
    }

    public static List<ShipRoom> CreateInitialRooms(DifficultyLevel difficulty = DifficultyLevel.Normal)
    {
        var rooms = new List<ShipRoom>
        {
            // --- CORE BUILT-IN ROOMS ---
            new()
            {
                Id = "cryo_core",
                SlotCode = "KRİYO",
                Type = ModuleType.CryoBay,
                Name = "Kriyo Uyku Salonu",
                Status = ModuleStatus.Active,
                Durability = 100f,
                BuildProgress = 100f,
                Level = 1,
                Bounds = new Rect2I(4, 14, 4, 6),
                DoorTile = new Vector2I(8, 16),
                WorkSpots = new() { new(5, 15), new(6, 15), new(5, 18), new(6, 18) },
                IsCore = true
            },
            new()
            {
                Id = "bridge_core",
                SlotCode = "KÖPRÜ",
                Type = ModuleType.Bridge,
                Name = "Komuta Köprüsü",
                Status = ModuleStatus.Active,
                Durability = 100f,
                BuildProgress = 100f,
                Level = 1,
                Bounds = new Rect2I(39, 14, 4, 6),
                DoorTile = new Vector2I(38, 16),
                WorkSpots = new() { new(40, 15), new(41, 16), new(41, 17), new(40, 18) },
                IsCore = true
            },

            // --- TOP WING BAYS (y: 8..14, door y: 15) ---
            new()
            {
                Id = "m2",
                SlotCode = "Ü1",
                Type = ModuleType.Generator,
                Name = "Reaktör Alpha",
                Status = ModuleStatus.Active,
                Durability = 100f,
                BuildProgress = 100f,
                Level = 1,
                Bounds = new Rect2I(9, 8, 5, 7),
                DoorTile = new Vector2I(11, 15),
                WorkSpots = MakeBayWorkSpots(new Rect2I(9, 8, 5, 7))
            },
            new()
            {
                Id = "m1",
                SlotCode = "Ü2",
                Type = ModuleType.LifeSupport,
                Name = "Ana Yaşam Destek",
                Status = ModuleStatus.Active,
                Durability = 100f,
                BuildProgress = 100f,
                Level = 1,
                Bounds = new Rect2I(15, 8, 5, 7),
                DoorTile = new Vector2I(17, 15),
                WorkSpots = MakeBayWorkSpots(new Rect2I(15, 8, 5, 7))
            },
            new()
            {
                Id = "m3",
                SlotCode = "Ü3",
                Type = ModuleType.Hydroponics,
                Name = "Sera A",
                Status = ModuleStatus.Active,
                Durability = 100f,
                BuildProgress = 100f,
                Level = 1,
                Bounds = new Rect2I(21, 8, 5, 7),
                DoorTile = new Vector2I(23, 15),
                WorkSpots = MakeBayWorkSpots(new Rect2I(21, 8, 5, 7))
            },
            new()
            {
                Id = "m6",
                SlotCode = "Ü4",
                Type = ModuleType.Empty,
                Name = "Boş Alan #1",
                Status = ModuleStatus.Offline,
                Bounds = new Rect2I(27, 8, 5, 7),
                DoorTile = new Vector2I(29, 15),
                WorkSpots = MakeBayWorkSpots(new Rect2I(27, 8, 5, 7))
            },
            new()
            {
                Id = "m7",
                SlotCode = "Ü5",
                Type = ModuleType.Empty,
                Name = "Boş Alan #2",
                Status = ModuleStatus.Offline,
                Bounds = new Rect2I(33, 8, 5, 7),
                DoorTile = new Vector2I(35, 15),
                WorkSpots = MakeBayWorkSpots(new Rect2I(33, 8, 5, 7))
            },

            // --- BOTTOM WING BAYS (y: 19..25, door y: 18) ---
            new()
            {
                Id = "m5",
                SlotCode = "A1",
                Type = ModuleType.Battery,
                Name = "Batarya",
                Status = ModuleStatus.Active,
                Durability = 100f,
                BuildProgress = 100f,
                Level = 1,
                Bounds = new Rect2I(9, 19, 5, 7),
                DoorTile = new Vector2I(11, 18),
                WorkSpots = MakeBayWorkSpots(new Rect2I(9, 19, 5, 7))
            },
            new()
            {
                Id = "m4",
                SlotCode = "A2",
                Type = ModuleType.Catcher,
                Name = "Göktaşı Yakalayıcı",
                Status = ModuleStatus.Active,
                Durability = 100f,
                BuildProgress = 100f,
                Level = 1,
                Bounds = new Rect2I(15, 19, 5, 7),
                DoorTile = new Vector2I(17, 18),
                WorkSpots = MakeBayWorkSpots(new Rect2I(15, 19, 5, 7))
            },
            new()
            {
                Id = "m8",
                SlotCode = "A3",
                Type = ModuleType.Empty,
                Name = "Boş Alan #3",
                Status = ModuleStatus.Offline,
                Bounds = new Rect2I(21, 19, 5, 7),
                DoorTile = new Vector2I(23, 18),
                WorkSpots = MakeBayWorkSpots(new Rect2I(21, 19, 5, 7))
            },
            new()
            {
                Id = "m9",
                SlotCode = "A4",
                Type = ModuleType.Empty,
                Name = "Boş Alan #4",
                Status = ModuleStatus.Offline,
                Bounds = new Rect2I(27, 19, 5, 7),
                DoorTile = new Vector2I(29, 18),
                WorkSpots = MakeBayWorkSpots(new Rect2I(27, 19, 5, 7))
            },
            new()
            {
                Id = "m10",
                SlotCode = "A5",
                Type = ModuleType.Empty,
                Name = "Boş Alan #5",
                Status = ModuleStatus.Offline,
                Bounds = new Rect2I(33, 19, 5, 7),
                DoorTile = new Vector2I(35, 18),
                WorkSpots = MakeBayWorkSpots(new Rect2I(33, 19, 5, 7))
            },

            // --- LOCKED HULL EXPANSION BAYS (t_extra_room_1 & t_extra_room_2) ---
            new()
            {
                Id = "m11_bonus",
                SlotCode = "G1",
                Type = ModuleType.Locked,
                Name = "Üst Gövde Genişletmesi",
                Status = ModuleStatus.Locked,
                Bounds = new Rect2I(21, 2, 5, 5),
                DoorTile = new Vector2I(23, 7),
                WorkSpots = MakeBayWorkSpots(new Rect2I(21, 2, 5, 5))
            },
            new()
            {
                Id = "m12_bonus",
                SlotCode = "G2",
                Type = ModuleType.Locked,
                Name = "Alt Gövde Genişletmesi",
                Status = ModuleStatus.Locked,
                Bounds = new Rect2I(21, 27, 5, 5),
                DoorTile = new Vector2I(23, 26),
                WorkSpots = MakeBayWorkSpots(new Rect2I(21, 27, 5, 5))
            }
        };

        // On Easy (Guided) difficulty, pre-install Water Purifier, Medbay, and Recreation Lounge so players have room to learn & strategize!
        if (difficulty == DifficultyLevel.Easy)
        {
            void InstallStarter(string roomId, ModuleType type)
            {
                var r = rooms.Find(x => x.Id == roomId);
                if (r == null) return;
                var def = ModuleCatalog.Modules[type];
                r.Type = type;
                r.Name = def.Label;
                r.Status = ModuleStatus.Active;
                r.Durability = 100f;
                r.BuildProgress = 100f;
                r.Level = 1;
                r.PowerEnabled = true;
                r.IsPowered = true;
            }

            InstallStarter("m6", ModuleType.Medbay);         // Ü4
            InstallStarter("m8", ModuleType.WaterPurifier);  // A3
            InstallStarter("m9", ModuleType.RecreationRoom); // A4
        }

        return rooms;
    }

    public static ShipTile[,] BuildGrid(IReadOnlyList<ShipRoom> rooms)
    {
        var grid = new ShipTile[MapWidth, MapHeight];
        for (int x = 0; x < MapWidth; x++)
        {
            for (int y = 0; y < MapHeight; y++)
            {
                grid[x, y] = new ShipTile { Kind = TileKind.Void };
            }
        }

        void Set(int x, int y, TileKind kind, string? roomId = null)
        {
            if (x >= 0 && x < MapWidth && y >= 0 && y < MapHeight)
            {
                grid[x, y].Kind = kind;
                grid[x, y].RoomId = roomId;
            }
        }

        // 1. Twin stern engine pods
        for (int y = 9; y <= 12; y++)
            for (int x = 2; x <= 7; x++)
                Set(x, y, x == 2 ? TileKind.Engine : TileKind.HullWall);

        for (int y = 21; y <= 24; y++)
            for (int x = 2; x <= 7; x++)
                Set(x, y, x == 2 ? TileKind.Engine : TileKind.HullWall);

        // 2. Main hull frame, spine corridor, bay walls
        for (int y = 7; y <= 26; y++)
        {
            for (int x = 8; x <= 38; x++)
            {
                bool outer = y == 7 || y == 26 || x == 8 || x == 38;
                if (outer)
                    Set(x, y, TileKind.HullWall);
                else if (y == 15 || y == 18)
                    Set(x, y, TileKind.InnerWall);
                else if (y == CorridorYTop || y == CorridorYBottom)
                    Set(x, y, TileKind.Corridor);
                else if (x == 14 || x == 20 || x == 26 || x == 32)
                    Set(x, y, TileKind.InnerWall);
                else
                    Set(x, y, TileKind.RoomFloor);
            }
        }

        // 3. Cryo vault shell (x: 3..8, y: 13..20)
        for (int y = 13; y <= 20; y++)
        {
            for (int x = 3; x <= 8; x++)
            {
                bool edge = x == 3 || x == 8 || y == 13 || y == 20;
                Set(x, y, edge ? TileKind.HullWall : TileKind.RoomFloor, edge ? null : "cryo_core");
            }
        }

        // 4. Bow command bridge with panoramic viewport windows (x: 38..43, y: 13..20)
        for (int y = 13; y <= 20; y++)
        {
            for (int x = 38; x <= 43; x++)
            {
                bool frontWindow = x == 43 && y >= 15 && y <= 18;
                bool edge = x == 38 || x == 43 || y == 13 || y == 20;
                if (frontWindow)
                    Set(x, y, TileKind.Window);
                else
                    Set(x, y, edge ? TileKind.HullWall : TileKind.RoomFloor, edge ? null : "bridge_core");
            }
        }

        // 5. Stamp rooms, hull expansion casings, and automatic bulkhead doors
        foreach (var room in rooms)
        {
            var b = room.Bounds;
            if (room.Id is "m11_bonus" or "m12_bonus")
            {
                for (int ry = b.Position.Y - 1; ry <= b.End.Y; ry++)
                {
                    for (int rx = b.Position.X - 1; rx <= b.End.X; rx++)
                    {
                        bool edge = rx == b.Position.X - 1 || rx == b.End.X || ry == b.Position.Y - 1 || ry == b.End.Y;
                        if (edge && rx >= 0 && rx < MapWidth && ry >= 0 && ry < MapHeight && grid[rx, ry].Kind == TileKind.Void)
                        {
                            Set(rx, ry, TileKind.HullWall);
                        }
                    }
                }
            }

            for (int ry = b.Position.Y; ry < b.End.Y; ry++)
            {
                for (int rx = b.Position.X; rx < b.End.X; rx++)
                {
                    Set(rx, ry, room.Status == ModuleStatus.Locked ? TileKind.LockedFloor : TileKind.RoomFloor, room.Id);
                }
            }

            if (room.Status != ModuleStatus.Locked)
            {
                Set(room.DoorTile.X, room.DoorTile.Y, TileKind.Door, room.Id);
                if (room.Id is "cryo_core" or "bridge_core")
                {
                    Set(room.DoorTile.X, room.DoorTile.Y + 1, TileKind.Door, room.Id);
                }
            }
            else
            {
                Set(room.DoorTile.X, room.DoorTile.Y, TileKind.HullWall);
            }
        }

        // Observation windows along dorsal & ventral hull
        foreach (int wx in new[] { 11, 17, 29, 35 })
        {
            Set(wx, 7, TileKind.Window);
            Set(wx, 26, TileKind.Window);
        }

        return grid;
    }

    public static List<PawnData> CreateInitialPawns(int count, DifficultyLevel difficulty = DifficultyLevel.Normal, System.Random? rng = null)
    {
        rng ??= new System.Random();
        var list = new List<PawnData>(count);

        for (int i = 0; i < count; i++)
        {
            var (name, callsign, skin, hair) = CrewNames.CreateIdentity(i);
            var (str, dex, intel, arch, trait) = CrewNames.RollInitialStats(rng, isCryoCivilian: false);
            int lane = i % 2 == 0 ? CorridorYTop : CorridorYBottom;
            int xPos = CorridorXMin + 1 + ((i * 2) % (CorridorXMax - CorridorXMin - 2));
            list.Add(new PawnData
            {
                Id = $"pawn_{i + 1}",
                Name = name,
                Callsign = callsign,
                Role = CrewRole.Idle,
                TilePosition = new Vector2(xPos + 0.5f, lane + 0.5f),
                Speed = 2.8f + (i % 4) * 0.2f,
                SkinColor = skin,
                HairColor = hair,
                Mood = 92f + (i % 8),
                Archetype = arch,
                Level = 1,
                Str = str,
                Dex = dex,
                Int = intel,
                Trait = trait,
                Health = CrewHealthStatus.Healthy
            });
        }

        // Assign starter roles to the colonists with the highest matching primary stats (STR/DEX/INT)
        var starterRoles = new List<CrewRole>
        {
            CrewRole.Building,
            CrewRole.Scavenging, CrewRole.Scavenging,
            CrewRole.Farming, CrewRole.Farming,
            CrewRole.Repair, CrewRole.Repair
        };

        if (difficulty == DifficultyLevel.Easy)
        {
            starterRoles.Add(CrewRole.Purification);
            starterRoles.Add(CrewRole.Medic);
            starterRoles.Add(CrewRole.Entertainment);
        }

        foreach (var role in starterRoles)
        {
            PawnData? best = null;
            float bestScore = float.MinValue;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Role != CrewRole.Idle) continue;
                float score = list[i].GetEffectiveRoleStat(role) * 10f + (list[i].Trait == PawnTrait.Meticulous ? 2f : 0f);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = list[i];
                }
            }
            if (best != null) best.Role = role;
        }

        return list;
    }

    public static bool IsWalkable(ShipTile[,] grid, int x, int y)
    {
        if (x < 0 || x >= MapWidth || y < 0 || y >= MapHeight) return false;
        return grid[x, y].Kind is TileKind.Corridor or TileKind.RoomFloor or TileKind.Door;
    }
}
