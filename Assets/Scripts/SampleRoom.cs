using SUNCGLoader;
using UnityEngine;
using Material = UnityEngine.Material;

// A small furnished living room built from primitives and generated textures.
//
// It stands in for a SUNCG house so that the project runs without the SUNCG
// dataset (which is no longer distributed, see the README). Everything is
// generated in code: no meshes or textures from SUNCG are used.
public static class SampleRoom
{
    const float width = 6.0f;   // x
    const float depth = 4.5f;   // z
    const float height = 2.7f;  // y

    // Places to look at the room from. The first one is where the demo starts.
    public static readonly CameraPose[] viewpoints = {
        Viewpoint(new Vector3(0.5f, 1.5f, -1.95f), new Vector3(-1.5f, 0.65f, 1.3f)),
        Viewpoint(new Vector3(-2.6f, 1.5f, -1.9f), new Vector3(1.6f, 0.8f, 0.6f)),
        Viewpoint(new Vector3(-2.5f, 1.4f, 1.7f), new Vector3(0.4f, 0.6f, -1.6f)),
    };

    static CameraPose Viewpoint(Vector3 position, Vector3 target)
    {
        return new CameraPose
        {
            position = position,
            towards = (target - position).normalized,
            up = Vector3.up,
            fieldOfView = 63.0f // typical of the SUNCG toolbox cameras
        };
    }

    public static GameObject Build()
    {
        GameObject root = new GameObject("SampleRoom");
        Transform room = root.transform;

        Material floor = Textured("Floor", Wood(new Color(0.62f, 0.44f, 0.27f), 8, 11), 3.0f, 2.0f);
        Material wall = Textured("Wall", Speckled(new Color(0.86f, 0.82f, 0.74f), 0.05f, 21), 3.0f, 2.0f);
        Material white = Plain("White", new Color(0.93f, 0.93f, 0.91f));
        Material darkWood = Textured("DarkWood", Wood(new Color(0.36f, 0.23f, 0.14f), 3, 31), 1.0f, 1.0f);
        Material lightWood = Textured("LightWood", Wood(new Color(0.72f, 0.56f, 0.38f), 4, 41), 1.0f, 1.0f);
        Material sofaFabric = Textured("SofaFabric", Speckled(new Color(0.30f, 0.34f, 0.42f), 0.08f, 51), 2.0f, 2.0f);
        Material cushion = Textured("Cushion", Speckled(new Color(0.42f, 0.46f, 0.55f), 0.08f, 61), 2.0f, 2.0f);
        Material armchairFabric = Textured("ArmchairFabric", Speckled(new Color(0.55f, 0.27f, 0.22f), 0.08f, 71), 2.0f, 2.0f);
        Material black = Plain("Black", new Color(0.06f, 0.06f, 0.07f));
        Material metal = Plain("Metal", new Color(0.55f, 0.55f, 0.57f));
        Material glass = Plain("WindowPane", new Color(0.72f, 0.84f, 0.93f));
        Material curtain = Textured("Curtain", Stripes(new Color(0.80f, 0.74f, 0.62f), new Color(0.70f, 0.63f, 0.52f), 12), 1.0f, 1.0f);
        Material lampShade = Plain("LampShade", new Color(0.95f, 0.90f, 0.75f));
        Material leaves = Textured("Leaves", Speckled(new Color(0.20f, 0.45f, 0.18f), 0.2f, 81), 2.0f, 2.0f);
        Material pot = Plain("Pot", new Color(0.66f, 0.36f, 0.24f));

        // Shell
        Box(room, "Floor", new Vector3(0, -0.05f, 0), new Vector3(width, 0.1f, depth), floor);
        Box(room, "Ceiling", new Vector3(0, height + 0.05f, 0), new Vector3(width, 0.1f, depth), white);
        Box(room, "WallNorth", new Vector3(0, height / 2, depth / 2 + 0.05f), new Vector3(width, height, 0.1f), wall);
        Box(room, "WallSouth", new Vector3(0, height / 2, -depth / 2 - 0.05f), new Vector3(width, height, 0.1f), wall);
        Box(room, "WallEast", new Vector3(width / 2 + 0.05f, height / 2, 0), new Vector3(0.1f, height, depth), wall);
        Box(room, "WallWest", new Vector3(-width / 2 - 0.05f, height / 2, 0), new Vector3(0.1f, height, depth), wall);
        Box(room, "BaseboardNorth", new Vector3(0, 0.05f, depth / 2 - 0.01f), new Vector3(width, 0.1f, 0.02f), white);
        Box(room, "BaseboardSouth", new Vector3(0, 0.05f, -depth / 2 + 0.01f), new Vector3(width, 0.1f, 0.02f), white);
        Box(room, "BaseboardEast", new Vector3(width / 2 - 0.01f, 0.05f, 0), new Vector3(0.02f, 0.1f, depth), white);
        Box(room, "BaseboardWest", new Vector3(-width / 2 + 0.01f, 0.05f, 0), new Vector3(0.02f, 0.1f, depth), white);

        // Window with curtains on the north wall
        Transform window = Group(room, "Window", new Vector3(1.6f, 1.45f, depth / 2), 0);
        Box(window, "Pane", new Vector3(0, 0, -0.01f), new Vector3(1.5f, 1.2f, 0.02f), glass);
        Box(window, "FrameTop", new Vector3(0, 0.63f, -0.03f), new Vector3(1.62f, 0.06f, 0.06f), white);
        Box(window, "FrameBottom", new Vector3(0, -0.63f, -0.04f), new Vector3(1.7f, 0.06f, 0.1f), white);
        Box(window, "FrameLeft", new Vector3(-0.78f, 0, -0.03f), new Vector3(0.06f, 1.2f, 0.06f), white);
        Box(window, "FrameRight", new Vector3(0.78f, 0, -0.03f), new Vector3(0.06f, 1.2f, 0.06f), white);
        Box(window, "FrameMiddle", new Vector3(0, 0, -0.03f), new Vector3(0.04f, 1.2f, 0.04f), white);
        Box(window, "CurtainLeft", new Vector3(-1.0f, -0.2f, -0.08f), new Vector3(0.4f, 2.1f, 0.08f), curtain);
        Box(window, "CurtainRight", new Vector3(1.0f, -0.2f, -0.08f), new Vector3(0.4f, 2.1f, 0.08f), curtain);
        Box(window, "CurtainRod", new Vector3(0, 0.88f, -0.08f), new Vector3(2.6f, 0.03f, 0.03f), metal);

        // Door on the west wall
        Transform door = Group(room, "Door", new Vector3(-width / 2, 0, -1.2f), 90);
        Box(door, "Leaf", new Vector3(0, 1.0f, 0.02f), new Vector3(0.85f, 2.0f, 0.04f), lightWood);
        Box(door, "FrameTop", new Vector3(0, 2.04f, 0.03f), new Vector3(1.0f, 0.08f, 0.06f), white);
        Box(door, "FrameLeft", new Vector3(-0.46f, 1.0f, 0.03f), new Vector3(0.08f, 2.0f, 0.06f), white);
        Box(door, "FrameRight", new Vector3(0.46f, 1.0f, 0.03f), new Vector3(0.08f, 2.0f, 0.06f), white);
        Ball(door, "Knob", new Vector3(0.33f, 1.0f, 0.07f), 0.07f, metal);

        // Sofa against the north wall, with a rug and coffee table in front
        Transform sofa = Group(room, "Sofa", new Vector3(-1.3f, 0, 1.75f), 0);
        Seat(sofa, 2.1f, 0.9f, sofaFabric, cushion, black, 3);
        Box(room, "Rug", new Vector3(-1.3f, 0.01f, 0.35f), new Vector3(2.4f, 0.02f, 1.6f),
            Textured("Rug", Rug(new Color(0.55f, 0.16f, 0.14f), new Color(0.85f, 0.76f, 0.58f)), 1.0f, 1.0f));
        Transform coffeeTable = Group(room, "CoffeeTable", new Vector3(-1.3f, 0, 0.45f), 0);
        Table(coffeeTable, 1.1f, 0.6f, 0.42f, darkWood);
        Box(coffeeTable, "Book", new Vector3(0.2f, 0.45f, 0.05f), new Vector3(0.24f, 0.04f, 0.17f), Plain("BookCover", new Color(0.15f, 0.35f, 0.55f)));
        Tube(coffeeTable, "Mug", new Vector3(-0.25f, 0.47f, -0.1f), 0.08f, 0.1f, white);

        // Armchair by the west wall, turned towards the coffee table
        Transform armchair = Group(room, "Armchair", new Vector3(-2.45f, 0, 0.5f), 260);
        Seat(armchair, 0.9f, 0.85f, armchairFabric, armchairFabric, black, 1);

        // TV on a low stand against the south wall
        Transform tv = Group(room, "TV", new Vector3(-1.3f, 0, -2.0f), 0);
        Box(tv, "Stand", new Vector3(0, 0.25f, 0), new Vector3(1.6f, 0.5f, 0.42f), darkWood);
        Box(tv, "Screen", new Vector3(0, 0.98f, 0), new Vector3(1.2f, 0.7f, 0.05f), black);
        Box(tv, "Foot", new Vector3(0, 0.56f, 0), new Vector3(0.35f, 0.12f, 0.18f), black);

        // Dining table and four chairs on the east side
        Transform dining = Group(room, "DiningTable", new Vector3(1.5f, 0, -0.7f), 0);
        Table(dining, 1.5f, 0.9f, 0.75f, lightWood);
        Tube(dining, "Bowl", new Vector3(0, 0.8f, 0), 0.3f, 0.08f, Plain("Bowl", new Color(0.25f, 0.5f, 0.55f)));
        Chair(Group(room, "ChairNorthWest", new Vector3(1.1f, 0, -0.05f), 0), darkWood);
        Chair(Group(room, "ChairNorthEast", new Vector3(1.9f, 0, -0.05f), 0), darkWood);
        Chair(Group(room, "ChairSouthWest", new Vector3(1.1f, 0, -1.35f), 180), darkWood);
        Chair(Group(room, "ChairSouthEast", new Vector3(1.9f, 0, -1.35f), 180), darkWood);
        Tube(room, "PendantCord", new Vector3(1.5f, 2.35f, -0.7f), 0.02f, 0.7f, black);
        Tube(room, "PendantShade", new Vector3(1.5f, 1.95f, -0.7f), 0.36f, 0.2f, lampShade);

        // Bookshelf against the east wall
        Transform shelf = Group(room, "Bookshelf", new Vector3(width / 2 - 0.17f, 0, 1.3f), 90);
        Box(shelf, "Back", new Vector3(0, 0.95f, 0.15f), new Vector3(1.2f, 1.9f, 0.03f), darkWood);
        Box(shelf, "SideLeft", new Vector3(-0.59f, 0.95f, 0), new Vector3(0.03f, 1.9f, 0.32f), darkWood);
        Box(shelf, "SideRight", new Vector3(0.59f, 0.95f, 0), new Vector3(0.03f, 1.9f, 0.32f), darkWood);
        for (int i = 0; i < 5; i++)
        {
            float y = 0.02f + i * 0.465f;
            Box(shelf, $"Shelf{i}", new Vector3(0, y, 0), new Vector3(1.2f, 0.03f, 0.32f), darkWood);
            if (i < 4)
            {
                Box(shelf, $"Books{i}", new Vector3(-0.08f + 0.05f * (i % 2), y + 0.16f, 0.02f), new Vector3(0.95f, 0.29f, 0.2f),
                    Textured($"Books{i}", Books(100 + i), 1.0f, 1.0f));
            }
        }

        // Floor lamp in the north west corner, plant in the south east corner
        Tube(room, "LampBase", new Vector3(-2.6f, 0.02f, 1.85f), 0.3f, 0.04f, metal);
        Tube(room, "LampPole", new Vector3(-2.6f, 0.75f, 1.85f), 0.03f, 1.45f, metal);
        Tube(room, "LampShade", new Vector3(-2.6f, 1.6f, 1.85f), 0.4f, 0.32f, lampShade);
        Tube(room, "PlantPot", new Vector3(2.55f, 0.2f, -1.85f), 0.38f, 0.4f, pot);
        Tube(room, "PlantStem", new Vector3(2.55f, 0.6f, -1.85f), 0.04f, 0.5f, darkWood);
        Ball(room, "PlantLeavesLow", new Vector3(2.55f, 0.95f, -1.85f), 0.6f, leaves);
        Ball(room, "PlantLeavesHigh", new Vector3(2.5f, 1.3f, -1.8f), 0.42f, leaves);

        // Pictures
        Picture(Group(room, "PictureNorth", new Vector3(-1.3f, 1.6f, depth / 2), 0), 1.1f, 0.7f, 201, darkWood);
        Picture(Group(room, "PictureSouth", new Vector3(1.5f, 1.55f, -depth / 2), 180), 0.8f, 0.8f, 202, black);
        Picture(Group(room, "PictureWest", new Vector3(-width / 2, 1.6f, 1.0f), 270), 0.6f, 0.8f, 203, lightWood);

        return root;
    }

    // ---- Furniture, built facing -z in the space of their group ----

    static void Seat(Transform parent, float seatWidth, float seatDepth, Material fabric, Material cushions, Material feet, int cushionCount)
    {
        Box(parent, "Base", new Vector3(0, 0.26f, 0), new Vector3(seatWidth, 0.28f, seatDepth), fabric);
        Box(parent, "Back", new Vector3(0, 0.6f, seatDepth / 2 - 0.1f), new Vector3(seatWidth, 0.5f, 0.2f), fabric);
        Box(parent, "ArmLeft", new Vector3(-seatWidth / 2 + 0.1f, 0.48f, 0), new Vector3(0.2f, 0.3f, seatDepth), fabric);
        Box(parent, "ArmRight", new Vector3(seatWidth / 2 - 0.1f, 0.48f, 0), new Vector3(0.2f, 0.3f, seatDepth), fabric);
        float cushionWidth = (seatWidth - 0.44f) / cushionCount;
        for (int i = 0; i < cushionCount; i++)
        {
            float x = -seatWidth / 2 + 0.22f + cushionWidth * (i + 0.5f);
            Box(parent, $"Cushion{i}", new Vector3(x, 0.46f, -0.08f), new Vector3(cushionWidth - 0.03f, 0.12f, seatDepth - 0.3f), cushions);
        }
        foreach (float x in new[] { -seatWidth / 2 + 0.08f, seatWidth / 2 - 0.08f })
        {
            foreach (float z in new[] { -seatDepth / 2 + 0.08f, seatDepth / 2 - 0.08f })
            {
                Box(parent, "Foot", new Vector3(x, 0.06f, z), new Vector3(0.07f, 0.12f, 0.07f), feet);
            }
        }
    }

    static void Table(Transform parent, float topWidth, float topDepth, float tableHeight, Material material)
    {
        Box(parent, "Top", new Vector3(0, tableHeight - 0.025f, 0), new Vector3(topWidth, 0.05f, topDepth), material);
        foreach (float x in new[] { -topWidth / 2 + 0.06f, topWidth / 2 - 0.06f })
        {
            foreach (float z in new[] { -topDepth / 2 + 0.06f, topDepth / 2 - 0.06f })
            {
                Box(parent, "Leg", new Vector3(x, (tableHeight - 0.05f) / 2, z), new Vector3(0.06f, tableHeight - 0.05f, 0.06f), material);
            }
        }
    }

    static void Chair(Transform parent, Material material)
    {
        Table(parent, 0.44f, 0.44f, 0.46f, material);
        Box(parent, "BackTop", new Vector3(0, 0.84f, 0.2f), new Vector3(0.44f, 0.2f, 0.04f), material);
        Box(parent, "BackLeft", new Vector3(-0.19f, 0.6f, 0.2f), new Vector3(0.05f, 0.3f, 0.04f), material);
        Box(parent, "BackRight", new Vector3(0.19f, 0.6f, 0.2f), new Vector3(0.05f, 0.3f, 0.04f), material);
    }

    static void Picture(Transform parent, float pictureWidth, float pictureHeight, int seed, Material frame)
    {
        Box(parent, "Frame", new Vector3(0, 0, -0.015f), new Vector3(pictureWidth + 0.08f, pictureHeight + 0.08f, 0.03f), frame);
        Box(parent, "Canvas", new Vector3(0, 0, -0.035f), new Vector3(pictureWidth, pictureHeight, 0.012f),
            Textured($"Painting{seed}", Painting(seed), 1.0f, 1.0f));
    }

    // ---- Primitives ----

    static Transform Group(Transform parent, string name, Vector3 position, float yaw)
    {
        Transform group = new GameObject(name).transform;
        group.SetParent(parent, false);
        group.localPosition = position;
        group.localRotation = Quaternion.Euler(0, yaw, 0);
        return group;
    }

    static void Box(Transform parent, string name, Vector3 center, Vector3 size, Material material)
    {
        Primitive(PrimitiveType.Cube, parent, name, center, size, material);
    }

    static void Ball(Transform parent, string name, Vector3 center, float diameter, Material material)
    {
        Primitive(PrimitiveType.Sphere, parent, name, center, Vector3.one * diameter, material);
    }

    // An upright cylinder
    static void Tube(Transform parent, string name, Vector3 center, float diameter, float tubeHeight, Material material)
    {
        Primitive(PrimitiveType.Cylinder, parent, name, center, new Vector3(diameter, tubeHeight / 2, diameter), material);
    }

    static void Primitive(PrimitiveType type, Transform parent, string name, Vector3 center, Vector3 scale, Material material)
    {
        GameObject primitive = GameObject.CreatePrimitive(type);
        primitive.name = name;
        Collider collider = primitive.GetComponent<Collider>();
        if (Application.isPlaying)
        {
            Object.Destroy(collider);
        }
        else
        {
            Object.DestroyImmediate(collider);
        }
        primitive.transform.SetParent(parent, false);
        primitive.transform.localPosition = center;
        primitive.transform.localScale = scale;
        primitive.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    // ---- Materials and generated textures ----

    static Material Plain(string name, Color color)
    {
        return new Material(Shader.Find(Config.defaultShader)) { name = name, color = color };
    }

    static Material Textured(string name, Texture2D texture, float tilingX, float tilingY)
    {
        Material material = Plain(name, Color.white);
        material.mainTexture = texture;
        material.mainTextureScale = new Vector2(tilingX, tilingY);
        return material;
    }

    const int textureSize = 128;

    delegate Color Pattern(float u, float v, System.Random random);

    static Texture2D Generate(int seed, Pattern pattern)
    {
        System.Random random = new System.Random(seed);
        Color[] pixels = new Color[textureSize * textureSize];
        for (int y = 0; y < textureSize; y++)
        {
            for (int x = 0; x < textureSize; x++)
            {
                pixels[y * textureSize + x] = pattern((x + 0.5f) / textureSize, (y + 0.5f) / textureSize, random);
            }
        }
        Texture2D texture = new Texture2D(textureSize, textureSize, TextureFormat.RGB24, true);
        texture.SetPixels(pixels);
        texture.Apply();
        texture.filterMode = FilterMode.Trilinear;
        texture.wrapMode = TextureWrapMode.Repeat;
        return texture;
    }

    static Color Shade(Color color, float amount)
    {
        return new Color(Mathf.Clamp01(color.r + amount), Mathf.Clamp01(color.g + amount), Mathf.Clamp01(color.b + amount));
    }

    static Texture2D Speckled(Color color, float strength, int seed)
    {
        return Generate(seed, (u, v, random) => Shade(color, ((float)random.NextDouble() - 0.5f) * strength));
    }

    static Texture2D Wood(Color color, int planks, int seed)
    {
        return Generate(seed, (u, v, random) =>
        {
            int plank = Mathf.FloorToInt(v * planks);
            float inPlank = v * planks - plank;
            float tone = (Mathf.PerlinNoise(plank * 7.3f + seed, 0.5f) - 0.5f) * 0.18f;
            float grain = (Mathf.PerlinNoise(u * 40.0f + plank * 13.0f, v * 3.0f + seed) - 0.5f) * 0.08f;
            float seam = inPlank < 0.04f ? -0.15f : 0.0f;
            return Shade(color, tone + grain + seam);
        });
    }

    static Texture2D Stripes(Color a, Color b, int count)
    {
        return Generate(0, (u, v, random) => Mathf.FloorToInt(u * count) % 2 == 0 ? a : b);
    }

    static Texture2D Rug(Color field, Color pattern)
    {
        return Generate(0, (u, v, random) =>
        {
            float border = Mathf.Min(Mathf.Min(u, 1 - u) * 1.5f, Mathf.Min(v, 1 - v));
            if (border < 0.05f || (border > 0.09f && border < 0.12f))
            {
                return pattern;
            }
            float diamond = Mathf.Abs(Mathf.Repeat(u * 6.0f, 1.0f) - 0.5f) + Mathf.Abs(Mathf.Repeat(v * 4.0f, 1.0f) - 0.5f);
            return border > 0.12f && diamond < 0.22f ? pattern : field;
        });
    }

    static Texture2D Books(int seed)
    {
        Color[] spines = new Color[24];
        System.Random pick = new System.Random(seed);
        for (int i = 0; i < spines.Length; i++)
        {
            spines[i] = Color.HSVToRGB((float)pick.NextDouble(), 0.35f + 0.4f * (float)pick.NextDouble(), 0.35f + 0.5f * (float)pick.NextDouble());
        }
        return Generate(seed, (u, v, random) =>
        {
            float position = u * spines.Length;
            bool gap = position - Mathf.Floor(position) < 0.08f;
            return gap ? new Color(0.1f, 0.08f, 0.07f) : spines[Mathf.FloorToInt(position) % spines.Length];
        });
    }

    static Texture2D Painting(int seed)
    {
        Color sky = Color.HSVToRGB(Mathf.Repeat(seed * 0.37f, 1.0f), 0.3f, 0.85f);
        Color land = Color.HSVToRGB(Mathf.Repeat(seed * 0.37f + 0.45f, 1.0f), 0.5f, 0.5f);
        Color accent = Color.HSVToRGB(Mathf.Repeat(seed * 0.37f + 0.8f, 1.0f), 0.7f, 0.8f);
        return Generate(seed, (u, v, random) =>
        {
            float horizon = 0.45f + (Mathf.PerlinNoise(u * 3.0f + seed, 0.0f) - 0.5f) * 0.3f;
            float blob = Mathf.PerlinNoise(u * 5.0f + seed, v * 5.0f);
            if (blob > 0.68f)
            {
                return accent;
            }
            return v < horizon ? land : sky;
        });
    }
}
