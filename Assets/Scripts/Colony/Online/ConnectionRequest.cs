using System;
using System.Text;
using Unity.Netcode;
using UnityEngine;

// Что второй игрок говорит хосту, стучась в игру: кто он и готов ли у него план города
public class ConnectionRequest {
    private const string PlayerKey = "player id", PlayerArgument = "-player";
    private const char Separator = '\n';

    public readonly string Player;
    public readonly ReturnTicket Ticket;

    private ConnectionRequest(string player, ReturnTicket ticket) {
        Player = player;
        Ticket = ticket;
    }

    public static void Write(ReturnTicket ticket) {
        NetworkManager.Singleton.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes($"{GetPlayer()}{Separator}{ticket}");
    }

    public static ConnectionRequest Read(byte[] payload) {
        string[] parts = Encoding.UTF8.GetString(payload ?? Array.Empty<byte>()).Split(Separator);
        return new ConnectionRequest(parts[0], parts.Length > 1 ? ReturnTicket.Parse(parts[1]) : null);
    }

    // По номеру хост узнаёт вылетевшего игрока, даже если его прежнее соединение ещё не признано потерянным.
    // Двум окнам на одном компьютере номера задаются при запуске
    private static string GetPlayer() {
        string[] arguments = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(arguments, PlayerArgument);
        if (index >= 0 && index + 1 < arguments.Length) {
            return arguments[index + 1];
        }

        if (!PlayerPrefs.HasKey(PlayerKey)) {
            PlayerPrefs.SetString(PlayerKey, Guid.NewGuid().ToString("N"));
            PlayerPrefs.Save();
        }

        return PlayerPrefs.GetString(PlayerKey);
    }
}
