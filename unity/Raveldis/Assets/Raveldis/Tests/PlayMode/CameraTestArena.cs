using UnityEngine;

namespace Raveldis.P1.Tests
{
    /// <summary>
    /// Arena pengujian kamera terisolasi P1.1-006 di koordinat offset (400, 0, 0).
    /// Tidak mengubah geometri produksi Hulu Laren.
    /// Berisi: zona terbuka, dinding, sudut sempit, pilar, lorong sempit, dan langit-langit rendah.
    /// </summary>
    public sealed class CameraTestArena
    {
        public readonly GameObject Root;

        public Vector3 OpenSpawn => new Vector3(400f, 0.08f, 0f);
        public Vector3 WallSpawn => new Vector3(400f, 0.08f, 20.0f);
        public Vector3 CornerSpawn => new Vector3(415f, 0.08f, 20.0f);
        public Vector3 PillarSpawn => new Vector3(430f, 0.08f, 20.0f);
        public Vector3 CorridorSpawn => new Vector3(400f, 0.08f, -20.0f);
        public Vector3 LowCeilingSpawn => new Vector3(420f, 0.08f, -20.0f);

        public CameraTestArena()
        {
            Root = new GameObject("IsolatedCameraTestArena");

            // Lantai utama luas (permukaan atas di y = 0)
            CreateBox("ArenaFloor", new Vector3(415f, -0.5f, 0f), new Vector3(90f, 1f, 90f));

            // 1. Dinding di belakang WallSpawn (z = 18.6, permukaan depan z = 19.1)
            CreateBox("TestWall", new Vector3(400f, 3f, 18.6f), new Vector3(10f, 6f, 1f));

            // 2. Sudut sempit 90 derajat di belakang-kiri CornerSpawn (x = 413.8 & z = 18.8)
            CreateBox("CornerWallBack", new Vector3(415f, 3f, 18.6f), new Vector3(6f, 6f, 0.8f));
            CreateBox("CornerWallLeft", new Vector3(413.6f, 3f, 20.5f), new Vector3(0.8f, 6f, 6f));

            // 3. Pilar tunggal di belakang PillarSpawn
            CreateBox("TestPillar", new Vector3(430f, 3f, 18.2f), new Vector3(1.0f, 6f, 1.0f));

            // 4. Lorong sempit lebar 1.8m (x = 398.7 dan x = 401.3 dengan tebal 0.8m -> celah bersih 1.8m)
            CreateBox("CorridorWallLeft", new Vector3(398.7f, 2.5f, -20f), new Vector3(0.8f, 5f, 16f));
            CreateBox("CorridorWallRight", new Vector3(401.3f, 2.5f, -20f), new Vector3(0.8f, 5f, 16f));

            // 5. Langit-langit rendah (permukaan bawah di y = 2.2m di atas lantai y = 0)
            CreateBox("LowCeilingRoof", new Vector3(420f, 2.45f, -20f), new Vector3(12f, 0.5f, 12f));
        }

        private void CreateBox(string name, Vector3 pos, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(Root.transform, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
        }

        public void Dispose()
        {
            if (Root != null) Object.DestroyImmediate(Root);
        }
    }
}
