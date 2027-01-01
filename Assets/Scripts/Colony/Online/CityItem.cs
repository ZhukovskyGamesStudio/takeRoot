using Unity.Netcode;

// Номер предмета в построенном городе, с единицы. Ноль — предмет не из города, его надо создать
public struct CityItem : INetworkSerializable {
    public int Number;

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter {
        serializer.SerializeValue(ref Number);
    }
}
