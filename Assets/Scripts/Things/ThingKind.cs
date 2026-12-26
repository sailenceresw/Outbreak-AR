// The real things the game's own model can tell apart. Only ever add new kinds at the end.
public enum ThingKind { Person, Bike, Vehicle, Seat, Plant, Bed, Table, Screen, Fridge }

public static class Things
{
    // what each of the model's outputs means here, in the order Tools~/Spotter/build_spotter.py keeps them:
    // person, bicycle, car, motorbike, bus, truck, chair, sofa, plant, bed, table, tv, laptop, fridge
    static readonly ThingKind[] Outputs =
    {
        ThingKind.Person, ThingKind.Bike, ThingKind.Vehicle, ThingKind.Bike, ThingKind.Vehicle, ThingKind.Vehicle, ThingKind.Seat,
        ThingKind.Seat, ThingKind.Plant, ThingKind.Bed, ThingKind.Table, ThingKind.Screen, ThingKind.Screen, ThingKind.Fridge,
    };

    public static int OutputCount => Outputs.Length;
    public static ThingKind OfOutput(int output) => Outputs[output];

    public static string Name(ThingKind kind)
    {
        switch (kind)
        {
            case ThingKind.Seat: return "SEAT";
            case ThingKind.Vehicle: return "CAR";
            default: return kind.ToString().ToUpper();
        }
    }

    // outdoors, where people drive and walk
    public static bool IsOutdoors(ThingKind kind) => kind == ThingKind.Vehicle || kind == ThingKind.Bike;
}
