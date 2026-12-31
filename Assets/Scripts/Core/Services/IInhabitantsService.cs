using System.Collections.Generic;

public interface IInhabitantsService : IService {
    IEnumerable<IInhabitant> GetInhabitants();
    IEnumerable<IInhabitant> GetInhabitants(Race race);
}
