/// One level: a name and the goal that decides when it is won.
public class LevelDefinition
{
    public readonly string name;
    public readonly LevelObjective objective;

    public LevelDefinition(string name, LevelObjective objective)
    {
        this.name = name;
        this.objective = objective;
    }
}
