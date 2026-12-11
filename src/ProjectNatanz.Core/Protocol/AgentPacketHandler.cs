using ProjectNatanz.Core.Data;
using ProjectNatanz.Core.Network;
using ProjectNatanz.Core.State;
using static ProjectNatanz.Core.Protocol.AgentOpcodes;

namespace ProjectNatanz.Core.Protocol;

/// <summary>
/// Agent sunucusu paketlerini ayrıştırıp <see cref="GameState"/> içindeki karakter, envanter,
/// çevredeki oyuncular, parti ve sohbet verilerini günceller.
/// </summary>
public sealed partial class AgentPacketHandler
{
    private readonly GameState _game;
    private readonly Func<ItemDatabase?>? _getItemDb;
    private readonly Dictionary<uint, uint> _recentCasts = new();
    /// <summary><see cref="_recentCasts"/> içindeki buff / heal kullanımları.</summary>
    private readonly HashSet<uint> _friendlyCasts = new();
    private MemoryStream? _charDataBuffer;
    /// <summary>Son karakter verisi; kendi kimliğimiz (0x3020) gelince içindeki konum okunur.</summary>
    private byte[]? _lastCharData;
    private MemoryStream? _groupSpawnBuffer;
    private byte _groupSpawnMode;
    private ushort _groupSpawnCount;
    private readonly HashSet<uint> _myAttackedTargets = new();
    private MemoryStream? _storageBuffer;

    public event Action<string>? Log;
    /// <summary>Client oyundan çıkış istedi (0x7005). Mod: 1 = Oyundan Çık, 2 = Karakter Seçimine Dön.</summary>
    public event Action<byte>? LogoutRequested;

    public AgentPacketHandler(GameState game, Func<ItemDatabase?>? getItemDb = null)
    {
        _game = game;
        _getItemDb = getItemDb;
    }

    public void Reset()
    {
        _charDataBuffer?.Dispose();
        _charDataBuffer = null;
        _groupSpawnBuffer?.Dispose();
        _groupSpawnBuffer = null;
        _groupSpawnMode = 0;
        _groupSpawnCount = 0;
        _recentCasts.Clear();
        _friendlyCasts.Clear();
    }

    public Packet? Handle(ProxySession session, PacketSource source, Packet packet)
    {
        if (source == PacketSource.Client)
        {
            if (packet.Opcode == ClientCharSelect)
                HandleCharSelect(packet);
            else if (packet.Opcode == ClientActionCommand)
                HandleClientActionCommand(packet);
            else if (packet.Opcode == ClientLogout && packet.Remaining >= 1)
                LogoutRequested?.Invoke(packet.ReadByte());
            return packet;
        }

        switch (packet.Opcode)
        {
            case ServerCharDataBegin:
                _charDataBuffer?.Dispose();
                _charDataBuffer = new MemoryStream();
                break;

            case ServerCharData:
                HandleCharDataChunk(packet);
                break;

            case ServerCharDataEnd:
                HandleCharDataEnd();
                break;

            case ServerSingleSpawn:
                HandleSingleSpawn(packet);
                break;

            case ServerSingleDespawn:
                HandleSingleDespawn(packet);
                break;

            case ServerGroupSpawnBegin:
                HandleGroupSpawnBegin(packet);
                break;

            case ServerGroupSpawnData:
                HandleGroupSpawnData(packet);
                break;

            case ServerGroupSpawnEnd:
                HandleGroupSpawnEnd();
                break;

            case ServerCharId:
                HandleCharId(packet);
                break;

            case ServerChat:
                HandleChat(packet);
                break;

            case ServerGameNotify:
                HandleGameNotify(packet);
                break;

            case ServerCustom:
                HandleServerCustom(packet);
                break;

            case ServerCharStats:
                HandleCharStats(packet);
                break;

            case ServerLevelUp:
                HandleLevelUp(packet);
                break;

            case ServerStatusUpdate:
                HandleStatusUpdate(packet);
                break;

            case ServerPartyData:
                HandlePartyData(packet);
                break;

            case ServerPartyUpdate:
                HandlePartyUpdate(packet);
                break;

            case ServerEntityState:
                HandleEntityState(packet);
                break;

            case ServerPositionSync:
                HandlePositionSync(packet);
                break;

            case ServerEntityMove:
                HandleEntityMove(packet);
                break;

            case ServerSelectObject:
                HandleSelectObjectResponse(packet);
                break;

            case ServerItemUse:
                HandleItemUseResponse(packet);
                break;

            case ServerInventoryOp:
                HandleInventoryOperation(packet);
                break;

            case ServerSkillBegin:
                HandleSkillBegin(packet);
                break;

            case ServerSkillEnd:
                HandleSkillEnd(packet);
                break;

            case ServerSkillLearn:
                HandleSkillLearn(packet);
                break;

            case ServerCharInfoUpdate:
                HandleCharInfoUpdate(packet);
                break;

            case ServerDurability:
                HandleDurability(packet);
                break;

            case ServerStorageBegin:
                _storageBuffer?.Dispose();
                _storageBuffer = new MemoryStream();
                break;

            case ServerStorageData:
                HandleStorageData(packet);
                break;

            case ServerStorageEnd:
                HandleStorageEnd();
                break;

            case ServerBuffAdd:
                HandleBuffAdd(packet);
                break;

            case ServerBuffEnd:
                HandleBuffEnd(packet);
                break;

            case ServerPvpCape:
                HandlePvpCape(packet);
                break;

            case ServerEntitySpeed:
                HandleEntitySpeed(packet);
                break;
        }

        return packet;
    }
}
