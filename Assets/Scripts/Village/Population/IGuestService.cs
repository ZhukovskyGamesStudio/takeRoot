namespace Survival {
    public interface IGuestService : IService {
        // Гость этой расы приходит сейчас, не дожидаясь срока
        void Invite(Race race);
    }
}
