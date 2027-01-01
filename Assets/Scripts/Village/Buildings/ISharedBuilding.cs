namespace Survival {
    // Постройка, которую считает хост. Записывается в ActiveObjects<ISharedBuilding>, состояние рассылает BuildingsSharing
    public interface ISharedBuilding {
        void Write(SharedWriter writer);
        void Read(SharedReader reader);
    }
}
