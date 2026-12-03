namespace LazyScreen;

/// <summary>
/// Petit generateur de QR codes (mode octets, correction d'erreur "M", versions 1 a 40),
/// pour l'appairage du telephone sans dependance externe.
/// </summary>
public sealed class QrCode
{
    public int Size { get; }
    readonly bool[,] modules;    // [y, x] : true = noir
    readonly bool[,] isFunction;

    static readonly int[] EccPerBlock = { -1, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22, 24, 24, 28, 28, 26, 26, 26, 26, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28 };
    static readonly int[] NumBlocks = { -1, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5, 5, 8, 9, 9, 10, 10, 11, 13, 14, 16, 17, 17, 18, 20, 21, 23, 25, 26, 28, 29, 31, 33, 35, 37, 38, 40, 43, 45, 47, 49 };
    const int FormatBitsM = 0;

    public bool this[int x, int y] => x >= 0 && y >= 0 && x < Size && y < Size && modules[y, x];

    public static QrCode FromText(string text) => new(System.Text.Encoding.UTF8.GetBytes(text));

    QrCode(byte[] data)
    {
        // plus petite version qui contient les donnees
        int version = 1;
        for (; ; version++)
        {
            if (version > 40) throw new ArgumentException("Texte trop long pour un QR code");
            int bits = 4 + (version <= 9 ? 8 : 16) + data.Length * 8;
            if (bits <= DataCodewords(version) * 8) break;
        }
        Size = version * 4 + 17;
        modules = new bool[Size, Size];
        isFunction = new bool[Size, Size];

        // ---- flux de bits : mode octets, longueur, donnees, fin, bourrage
        var bb = new List<bool>();
        void Append(int val, int len) { for (int i = len - 1; i >= 0; i--) bb.Add(((val >> i) & 1) != 0); }
        Append(0b0100, 4);
        Append(data.Length, version <= 9 ? 8 : 16);
        foreach (byte b in data) Append(b, 8);
        int capacity = DataCodewords(version) * 8;
        Append(0, Math.Min(4, capacity - bb.Count));
        Append(0, (8 - bb.Count % 8) % 8);
        for (int pad = 0xEC; bb.Count < capacity; pad ^= 0xEC ^ 0x11) Append(pad, 8);
        var dataCodewords = new byte[bb.Count / 8];
        for (int i = 0; i < bb.Count; i++) if (bb[i]) dataCodewords[i >> 3] |= (byte)(1 << (7 - (i & 7)));

        DrawFunctionPatterns(version);
        DrawCodewords(AddEccAndInterleave(dataCodewords, version));

        // ---- choix du masque : penalite la plus faible
        int best = 0, bestPenalty = int.MaxValue;
        for (int m = 0; m < 8; m++)
        {
            ApplyMask(m);
            DrawFormatBits(m);
            int p = Penalty();
            if (p < bestPenalty) { best = m; bestPenalty = p; }
            ApplyMask(m); // annule (XOR)
        }
        ApplyMask(best);
        DrawFormatBits(best);
    }

    // ------------------------------------------------------------------ capacites

    static int RawDataModules(int ver)
    {
        int result = (16 * ver + 128) * ver + 64;
        if (ver >= 2)
        {
            int numAlign = ver / 7 + 2;
            result -= (25 * numAlign - 10) * numAlign - 55;
            if (ver >= 7) result -= 36;
        }
        return result;
    }

    static int DataCodewords(int ver) => RawDataModules(ver) / 8 - EccPerBlock[ver] * NumBlocks[ver];

    // ------------------------------------------------------------------ motifs fixes

    void SetFunction(int x, int y, bool dark) { modules[y, x] = dark; isFunction[y, x] = true; }

    void DrawFunctionPatterns(int version)
    {
        for (int i = 0; i < Size; i++) { SetFunction(6, i, i % 2 == 0); SetFunction(i, 6, i % 2 == 0); }
        DrawFinder(3, 3); DrawFinder(Size - 4, 3); DrawFinder(3, Size - 4);

        var pos = AlignmentPositions(version);
        int n = pos.Length;
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
                if (!(i == 0 && j == 0 || i == 0 && j == n - 1 || i == n - 1 && j == 0))
                    for (int dy = -2; dy <= 2; dy++)
                        for (int dx = -2; dx <= 2; dx++)
                            SetFunction(pos[i] + dx, pos[j] + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);

        DrawFormatBits(0); // reserve la place, redessine plus tard
        if (version >= 7)
        {
            int rem = version;
            for (int i = 0; i < 12; i++) rem = (rem << 1) ^ ((rem >> 11) * 0x1F25);
            int bits = version << 12 | rem;
            for (int i = 0; i < 18; i++)
            {
                bool bit = ((bits >> i) & 1) != 0;
                int a = Size - 11 + i % 3, b = i / 3;
                SetFunction(a, b, bit);
                SetFunction(b, a, bit);
            }
        }
    }

    void DrawFinder(int cx, int cy)
    {
        for (int dy = -4; dy <= 4; dy++)
            for (int dx = -4; dx <= 4; dx++)
            {
                int dist = Math.Max(Math.Abs(dx), Math.Abs(dy)), x = cx + dx, y = cy + dy;
                if (x >= 0 && x < Size && y >= 0 && y < Size) SetFunction(x, y, dist != 2 && dist != 4);
            }
    }

    int[] AlignmentPositions(int ver)
    {
        if (ver == 1) return Array.Empty<int>();
        int numAlign = ver / 7 + 2;
        int step = ver == 32 ? 26 : (ver * 4 + numAlign * 2 + 1) / (numAlign * 2 - 2) * 2;
        var result = new int[numAlign];
        result[0] = 6;
        for (int i = numAlign - 1, p = Size - 7; i >= 1; i--, p -= step) result[i] = p;
        return result;
    }

    void DrawFormatBits(int mask)
    {
        int data = FormatBitsM << 3 | mask, rem = data;
        for (int i = 0; i < 10; i++) rem = (rem << 1) ^ ((rem >> 9) * 0x537);
        int bits = (data << 10 | rem) ^ 0x5412;
        bool Bit(int i) => ((bits >> i) & 1) != 0;

        for (int i = 0; i <= 5; i++) SetFunction(8, i, Bit(i));
        SetFunction(8, 7, Bit(6));
        SetFunction(8, 8, Bit(7));
        SetFunction(7, 8, Bit(8));
        for (int i = 9; i < 15; i++) SetFunction(14 - i, 8, Bit(i));

        for (int i = 0; i < 8; i++) SetFunction(Size - 1 - i, 8, Bit(i));
        for (int i = 8; i < 15; i++) SetFunction(8, Size - 15 + i, Bit(i));
        SetFunction(8, Size - 8, true); // module toujours noir
    }

    // ------------------------------------------------------------------ correction d'erreur (Reed-Solomon)

    static byte[] AddEccAndInterleave(byte[] data, int ver)
    {
        int numBlocks = NumBlocks[ver], eccLen = EccPerBlock[ver];
        int rawCodewords = RawDataModules(ver) / 8;
        int numShort = numBlocks - rawCodewords % numBlocks;
        int shortLen = rawCodewords / numBlocks;

        var divisor = RsDivisor(eccLen);
        var blocks = new List<byte[]>();
        for (int i = 0, k = 0; i < numBlocks; i++)
        {
            int datLen = shortLen - eccLen + (i < numShort ? 0 : 1);
            var dat = data.Skip(k).Take(datLen).ToArray();
            k += datLen;
            var ecc = RsRemainder(dat, divisor);
            var block = new byte[shortLen + 1];
            Array.Copy(dat, block, datLen);
            Array.Copy(ecc, 0, block, shortLen + 1 - eccLen, eccLen); // les blocs courts gardent un trou avant l'ECC
            blocks.Add(block);
        }

        var result = new List<byte>();
        for (int i = 0; i < shortLen + 1; i++)
            for (int j = 0; j < blocks.Count; j++)
                if (i != shortLen - eccLen || j >= numShort) result.Add(blocks[j][i]);
        return result.ToArray();
    }

    static byte[] RsDivisor(int degree)
    {
        var result = new byte[degree];
        result[degree - 1] = 1;
        int root = 1;
        for (int i = 0; i < degree; i++)
        {
            for (int j = 0; j < degree; j++)
            {
                result[j] = Mul(result[j], root);
                if (j + 1 < degree) result[j] ^= result[j + 1];
            }
            root = Mul(root, 0x02);
        }
        return result;
    }

    static byte[] RsRemainder(byte[] data, byte[] divisor)
    {
        var result = new byte[divisor.Length];
        foreach (byte b in data)
        {
            int factor = b ^ result[0];
            Array.Copy(result, 1, result, 0, result.Length - 1);
            result[^1] = 0;
            for (int i = 0; i < result.Length; i++) result[i] ^= Mul(divisor[i], factor);
        }
        return result;
    }

    static byte Mul(int x, int y)
    {
        int z = 0;
        for (int i = 7; i >= 0; i--)
        {
            z = (z << 1) ^ ((z >> 7) * 0x11D);
            z ^= ((y >> i) & 1) * x;
        }
        return (byte)z;
    }

    // ------------------------------------------------------------------ placement et masques

    void DrawCodewords(byte[] data)
    {
        int i = 0;
        for (int right = Size - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5;
            for (int vert = 0; vert < Size; vert++)
                for (int j = 0; j < 2; j++)
                {
                    int x = right - j;
                    bool upward = ((right + 1) & 2) == 0;
                    int y = upward ? Size - 1 - vert : vert;
                    if (!isFunction[y, x] && i < data.Length * 8)
                    {
                        modules[y, x] = ((data[i >> 3] >> (7 - (i & 7))) & 1) != 0;
                        i++;
                    }
                }
        }
    }

    void ApplyMask(int mask)
    {
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                if (isFunction[y, x]) continue;
                bool invert = mask switch
                {
                    0 => (x + y) % 2 == 0,
                    1 => y % 2 == 0,
                    2 => x % 3 == 0,
                    3 => (x + y) % 3 == 0,
                    4 => (x / 3 + y / 2) % 2 == 0,
                    5 => x * y % 2 + x * y % 3 == 0,
                    6 => (x * y % 2 + x * y % 3) % 2 == 0,
                    _ => ((x + y) % 2 + x * y % 3) % 2 == 0,
                };
                if (invert) modules[y, x] = !modules[y, x];
            }
    }

    /// <summary>Penalite simplifiee (suites, carres 2x2, motifs de reperage, equilibre noir/blanc).</summary>
    int Penalty()
    {
        int p = 0;
        for (int pass = 0; pass < 2; pass++)
            for (int a = 0; a < Size; a++)
            {
                int run = 0; bool last = false;
                for (int b = 0; b < Size; b++)
                {
                    bool c = pass == 0 ? modules[a, b] : modules[b, a];
                    if (b > 0 && c == last) { run++; if (run == 5) p += 3; else if (run > 5) p++; }
                    else { run = 1; last = c; }
                }
                for (int b = 0; b + 6 < Size; b++)
                {
                    bool M(int k) => pass == 0 ? modules[a, b + k] : modules[b + k, a];
                    if (M(0) && !M(1) && M(2) && M(3) && M(4) && !M(5) && M(6)) p += 40;
                }
            }
        for (int y = 0; y + 1 < Size; y++)
            for (int x = 0; x + 1 < Size; x++)
            {
                bool c = modules[y, x];
                if (c == modules[y, x + 1] && c == modules[y + 1, x] && c == modules[y + 1, x + 1]) p += 3;
            }
        int dark = 0;
        foreach (bool m in modules) if (m) dark++;
        int total = Size * Size;
        p += (Math.Abs(dark * 20 - total * 10) + total - 1) / total * 10;
        return p;
    }

    // ------------------------------------------------------------------ image

    public Bitmap ToBitmap(int pixelsPerModule, int border = 4)
    {
        int dim = (Size + border * 2) * pixelsPerModule;
        var bmp = new Bitmap(dim, dim);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.White);
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                if (modules[y, x])
                    g.FillRectangle(Brushes.Black, (x + border) * pixelsPerModule, (y + border) * pixelsPerModule, pixelsPerModule, pixelsPerModule);
        return bmp;
    }
}
