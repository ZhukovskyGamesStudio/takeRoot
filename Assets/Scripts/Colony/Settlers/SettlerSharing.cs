using System.Linq;
using UnityEngine;

// Второй игрок видит имя, нужды, сон и место каждого поселенца. Ходьба идёт отдельно, шаг за шагом
public class SettlerSharing {
    private const float Interval = 0.25f, NeedStep = 0.5f, PlaceStep = 1f / 32f;

    public SettlerSharing(ISharingService sharing) {
        sharing.ShareEach("settlers", () => ActiveObjects<AI.Settler>.All.Concat(ActiveObjects<IVisitor>.All.Select(v => v.Settler)), (writer, settler) => writer.WriteReference(settler), Write, FindReady, Read, Interval);
    }

    public static AI.Settler FindReady(SharedReader reader) => reader.ReadReference<AI.Settler>() is { IsReady: true } settler ? settler : null;

    private static void Write(SharedWriter writer, AI.Settler settler) {
        AI.SettlerData data = settler.Data;
        Settler_Needs needs = data.needs.Value;
        writer.Write(data.names.Name ?? string.Empty);
        writer.Write(data.tactical.IsTactical);
        writer.WriteRounded(needs.Hp, NeedStep);
        writer.WriteRounded(needs.Energy.currentEnergy, NeedStep);
        writer.WriteRounded(needs.SatietyData.currentSatiety, NeedStep);
        writer.WriteRounded(needs.CareData.currentCare, NeedStep);
        writer.Write(needs.Energy.isSleeping);
        writer.Write(needs.SatietyData.isDrinking);
        writer.Write(needs.CareData.isTakingCareOf);

        Vector2 place = default;
        bool isLeft = false, isStanding = settler.Mover is Mover mover && mover.TryGetRest(out place, out isLeft);
        writer.Write(isStanding);
        if (isStanding) {
            writer.Write(isLeft);
            writer.WriteRounded(place.x, PlaceStep);
            writer.WriteRounded(place.y, PlaceStep);
        }
    }

    private static void Read(SharedReader reader, AI.Settler settler) {
        AI.SettlerData data = settler.Data;
        Settler_Needs needs = data.needs.Value;
        data.names.Name = reader.ReadString();
        data.tactical.IsTactical = reader.ReadBoolean();
        needs.Hp = reader.ReadRounded(NeedStep);
        needs.Energy.currentEnergy = reader.ReadRounded(NeedStep);
        needs.SatietyData.currentSatiety = reader.ReadRounded(NeedStep);
        needs.CareData.currentCare = reader.ReadRounded(NeedStep);
        needs.Energy.isSleeping = reader.ReadBoolean();
        needs.SatietyData.isDrinking = reader.ReadBoolean();
        needs.CareData.isTakingCareOf = reader.ReadBoolean();
        if (reader.ReadBoolean() && settler.Mover is Mover mover) {
            bool isLeft = reader.ReadBoolean();
            mover.SetRest(new Vector2(reader.ReadRounded(PlaceStep), reader.ReadRounded(PlaceStep)), isLeft);
        }
    }
}
