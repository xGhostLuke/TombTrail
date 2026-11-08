namespace Scripts {
    public enum MapSymbolKind {
        Terrain = 0,     // paints tiles only
        PlayerStart = 1, // moves the player of the scene here
        Spawn = 2,       // places a prefab here, for example an enemy
        Note = 3         // paints the ground and reports the position, for things placed by hand (villagers)
    }
}
