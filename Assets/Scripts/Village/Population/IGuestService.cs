namespace Survival {
    public interface IGuestService : IService {
        // Позвать гостя сейчас, не дожидаясь срока
        void Invite();
    }
}
