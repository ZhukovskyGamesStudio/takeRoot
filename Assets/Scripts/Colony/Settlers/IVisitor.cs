// Гость у дома: ещё не свой, поэтому среди поселенцев его нет. Все гости лежат в ActiveObjects<IVisitor>
public interface IVisitor {
    AI.Settler Settler { get; }
}
