using System.Buffers.Binary;
using System.Text;

namespace Ekipzen.Infrastructure.Spreadsheets;

/// <summary>
/// Eski Office dosyalarının kabı (MS-CFB, sürüm 3): içinde tek bir akış taşıyan küçük bir dosya sistemi.
/// </summary>
internal static class CompoundFile
{
    private const int SectorSize = 512;
    private const int EntriesPerSector = SectorSize / 4;

    /// <summary>Yerleşim tablosunun başlığa sığan parçaları. Aşan dosya zincir ister; 7 MB'lık bir akışa kadar gerekmez.</summary>
    private const int HeaderFatSectors = 109;

    /// <summary>Bundan küçük akış ayrı bir küçük kesim düzeni isterdi; akış bu boya sıfırla tamamlanır.</summary>
    private const int MinimumStream = 4096;

    private const uint EndOfChain = 0xFFFFFFFE;
    private const uint Free = 0xFFFFFFFF;
    private const uint FatSector = 0xFFFFFFFD;

    private static readonly byte[] Signature = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];

    /// <param name="streamName">Akışın adı.</param>
    /// <param name="content">Akışın içeriği. Sonuna sıfır eklenebilir; okuyan, içeriğin kendi bitiş işaretine bakmalıdır.</param>
    public static byte[] Wrap(string streamName, ReadOnlySpan<byte> content)
    {
        var streamLength = Math.Max(content.Length, MinimumStream);
        var streamSectors = SectorsFor(streamLength, SectorSize);
        var fatSectors = 1;
        while (streamSectors + 1 + fatSectors > fatSectors * EntriesPerSector)
        {
            fatSectors++;
        }

        if (fatSectors > HeaderFatSectors)
        {
            throw new InvalidOperationException("Dosya bu biçime sığmayacak kadar büyük.");
        }

        // Sıra: başlık, akış, dizin, yerleşim tablosu.
        var file = new byte[SectorSize * (1 + streamSectors + 1 + fatSectors)];
        WriteHeader(file, directorySector: streamSectors, fatSectors);
        content.CopyTo(file.AsSpan(SectorSize));
        WriteDirectory(file.AsSpan(SectorSize * (1 + streamSectors), SectorSize), streamName, streamLength);
        WriteFat(file.AsSpan(SectorSize * (2 + streamSectors)), streamSectors, fatSectors);
        return file;
    }

    private static int SectorsFor(int length, int size) => (length + size - 1) / size;

    private static void WriteHeader(Span<byte> header, int directorySector, int fatSectors)
    {
        Signature.CopyTo(header);
        BinaryPrimitives.WriteUInt16LittleEndian(header[24..], 0x3E);
        BinaryPrimitives.WriteUInt16LittleEndian(header[26..], 3);
        BinaryPrimitives.WriteUInt16LittleEndian(header[28..], 0xFFFE);
        BinaryPrimitives.WriteUInt16LittleEndian(header[30..], 9);
        BinaryPrimitives.WriteUInt16LittleEndian(header[32..], 6);
        BinaryPrimitives.WriteInt32LittleEndian(header[44..], fatSectors);
        BinaryPrimitives.WriteInt32LittleEndian(header[48..], directorySector);
        BinaryPrimitives.WriteInt32LittleEndian(header[56..], MinimumStream);
        BinaryPrimitives.WriteUInt32LittleEndian(header[60..], EndOfChain);
        BinaryPrimitives.WriteUInt32LittleEndian(header[68..], EndOfChain);
        for (var i = 0; i < HeaderFatSectors; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(
                header[(76 + (4 * i))..], i < fatSectors ? (uint)(directorySector + 1 + i) : Free);
        }
    }

    private static void WriteDirectory(Span<byte> sector, string streamName, int streamLength)
    {
        const int entry = 128;
        WriteEntry(sector, "Root Entry", type: 5, child: 1, start: EndOfChain, length: 0);
        WriteEntry(sector[entry..], streamName, type: 2, child: Free, start: 0, streamLength);
        for (var i = 2; i < SectorSize / entry; i++)
        {
            WriteEntry(sector[(entry * i)..], string.Empty, type: 0, child: Free, start: 0, length: 0);
        }
    }

    private static void WriteEntry(Span<byte> entry, string name, byte type, uint child, uint start, int length)
    {
        Encoding.Unicode.GetBytes(name, entry);
        BinaryPrimitives.WriteUInt16LittleEndian(entry[64..], (ushort)(name.Length == 0 ? 0 : (name.Length + 1) * 2));
        entry[66] = type;
        entry[67] = 1;
        BinaryPrimitives.WriteUInt32LittleEndian(entry[68..], Free);
        BinaryPrimitives.WriteUInt32LittleEndian(entry[72..], Free);
        BinaryPrimitives.WriteUInt32LittleEndian(entry[76..], child);
        BinaryPrimitives.WriteUInt32LittleEndian(entry[116..], start);
        BinaryPrimitives.WriteInt32LittleEndian(entry[120..], length);
    }

    private static void WriteFat(Span<byte> table, int streamSectors, int fatSectors)
    {
        for (var i = 0; i < fatSectors * EntriesPerSector; i++)
        {
            var next = i switch
            {
                _ when i < streamSectors - 1 => (uint)(i + 1),
                _ when i <= streamSectors => EndOfChain,
                _ when i <= streamSectors + fatSectors => FatSector,
                _ => Free,
            };
            BinaryPrimitives.WriteUInt32LittleEndian(table[(4 * i)..], next);
        }
    }
}
