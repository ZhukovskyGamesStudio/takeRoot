using AI;
using Unity.Netcode;
using UnityEngine;

public class Gravestone : NetworkBehaviour {
    public void SetData(string settlerName, DeathCause cause) {
        UpdateMainData(settlerName, cause.GetNameKey());
        UpdateGravestoneClientRpc(settlerName, cause.GetNameKey());
    }

    [ClientRpc]
    private void UpdateGravestoneClientRpc(string settlerName, string cause) {
        UpdateMainData(settlerName, cause);
    }

    public static void RegisterCatchUp(ISharingService sharing) {
        sharing.CatchUpEach<Gravestone>("gravestones", _ => true, (writer, stone) => {
            writer.Write(stone.MainInfo.Name ?? string.Empty);
            writer.Write(stone.MainInfo.Description ?? string.Empty);
        }, (reader, stone) => stone.UpdateMainData(reader.ReadString(), reader.ReadString()));
    }

    private MainInfoData MainInfo => GetComponent<CommandTarget>().Data.MainInfoData;

    private void UpdateMainData(string settlerName, string cause) {
        MainInfo.Name = settlerName;
        MainInfo.Description = cause;
    }
}