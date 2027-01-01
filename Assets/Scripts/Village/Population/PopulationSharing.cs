namespace Survival {
    // Проращиватели и ремонтные стенды работают у хоста, второй игрок видит, на чём они остановились
    public class PopulationSharing {
        public PopulationSharing(ISharingService sharing) {
            sharing.ShareEach("germinators", () => ActiveObjects<Germinator>.All, (writer, station) => writer.WriteReference(station), (writer, station) => station.Write(writer),
                reader => reader.ReadReference<Germinator>(), (reader, station) => station.Read(reader));
            sharing.ShareEach("repair stands", () => ActiveObjects<RepairStand>.All, (writer, stand) => writer.WriteReference(stand), (writer, stand) => stand.Write(writer),
                reader => reader.ReadReference<RepairStand>(), (reader, stand) => stand.Read(reader));
        }
    }
}
