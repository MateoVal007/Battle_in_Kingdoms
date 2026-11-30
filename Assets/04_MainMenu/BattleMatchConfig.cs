using UnityEngine;

namespace Kingdoms.Menu
{
    public enum BattleLevelId
    {
        Level1_Village = 0,  // Nivel 1 · Asalto al Pueblo (Guerrero + Mago)
        Level2_Survival = 1, // Nivel 2 · Supervivencia en la Plaza (Guerrero + Mago)
        Level3_ShootEmUp = 2 // Nivel 3 · Fortaleza Aérea Sci-Fi (Animal Ágil + Valkiria)
    }

    // Persistent match configuration passed cleanly from Main Menu into Level 1, 2, or 3.
    public static class BattleMatchConfig
    {
        public static bool LaunchedFromMenu;
        public static bool IsOnline;
        public static bool IsHost = true;
        public static bool IsPublicRoom = true;
        public static string RoomCode = "BK-1001";
        public static BattleLevelId SelectedLevel = BattleLevelId.Level1_Village;

        // Character slot chosen by Host (0 = first hero of level, 1 = second hero of level).
        // Client automatically receives (1 - HostHeroSlot) — strictly enforcing unique characters per GDD!
        public static int HostHeroSlot = 0;

        public static int LocalHeroSlot => IsOnline ? (IsHost ? HostHeroSlot : 1 - HostHeroSlot) : HostHeroSlot;

        public static string LevelTitle(BattleLevelId id) => id switch
        {
            BattleLevelId.Level1_Village => "Nivel 1 · Asalto al Pueblo",
            BattleLevelId.Level2_Survival => "Nivel 2 · Supervivencia en la Plaza",
            BattleLevelId.Level3_ShootEmUp => "Nivel 3 · Fortaleza Aérea Sci-Fi",
            _ => "Nivel 1"
        };

        public static string LevelShort(BattleLevelId id) => id switch
        {
            BattleLevelId.Level1_Village => "Nivel 1 · Pueblo",
            BattleLevelId.Level2_Survival => "Nivel 2 · Supervivencia",
            BattleLevelId.Level3_ShootEmUp => "Nivel 3 · Fortaleza Sci-Fi",
            _ => "Nivel 1"
        };

        public static string LevelSubtitle(BattleLevelId id) => id switch
        {
            BattleLevelId.Level1_Village => "Plataformas y combate cooperativo · 2 jugadores",
            BattleLevelId.Level2_Survival => "Arena 3D de oleadas y defensa · 2 jugadores",
            BattleLevelId.Level3_ShootEmUp => "Vuelo 360° Sci-Fi + cámaras con escaleras · 2 jugadores",
            _ => ""
        };

        public static string SceneName(BattleLevelId id, bool online) => id switch
        {
            BattleLevelId.Level1_Village => online ? "Pueblo_Online" : "Pueblo_01_Blockout",
            BattleLevelId.Level2_Survival => "Supervivencia_02",
            BattleLevelId.Level3_ShootEmUp => "ShootEmUp_03",
            _ => "Pueblo_01_Blockout"
        };

        // Strictly 2 heroes per level per user & GDD design:
        // Level 1 & 2 -> Warrior (0) & Mage (1)
        // Level 3     -> Animal Ágil (0) & Valkiria (1)
        public static string HeroName(BattleLevelId id, int slot)
        {
            if (id == BattleLevelId.Level3_ShootEmUp)
                return slot == 0 ? "Animal Ágil" : "Valkiria";
            return slot == 0 ? "Guerrero" : "Mago";
        }

        public static string HeroRoleDesc(BattleLevelId id, int slot)
        {
            if (id == BattleLevelId.Level3_ShootEmUp)
            {
                return slot == 0
                    ? "Doble salto · Arco rápido · Flecha cargada perforante"
                    : "Abanico de 3 flechas · Alas 3D · Vuelo limitado (2 s)";
            }
            return slot == 0
                ? "Espada y escudo · Bloqueo frontal · Armadura pesada"
                : "Hechizos de Fuego, Hielo (congela 3 s) y Protección";
        }

        public static string GenerateRoomCode()
        {
            const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            var c = new char[4];
            for (int i = 0; i < 4; i++)
                c[i] = chars[Random.Range(0, chars.Length)];
            return "BK-" + new string(c);
        }
    }
}
