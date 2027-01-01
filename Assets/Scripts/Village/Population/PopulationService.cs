using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Рождает поселенцев только хост. Тело второму игроку покажет NGO, а кто это и откуда, приходит следом
    public class PopulationService : IPopulationService {
        private const string ArrivedKey = "settler arrived";

        private readonly PopulationConfig _config;
        private readonly INetworkService _network;
        private readonly ISharingService _sharing;
        private readonly SettlerNames _names = new();
        private readonly Dictionary<SettlerOrigin, int> _arrived = new();

        public event Action<AI.Settler> Arrived;
        public event Action<AI.Settler> Died;
        public int DeathsCount { get; private set; }

        public PopulationService(PopulationConfig config, INetworkService network, ISharingService sharing) {
            _config = config;
            _network = network;
            _sharing = sharing;
            _sharing.Listen(ArrivedKey, Meet);
            _sharing.CatchUp("population history", WriteHistory, ReadHistory);
        }

        private void WriteHistory(SharedWriter writer) {
            writer.Write(DeathsCount);
            writer.Write((byte)_arrived.Count);
            foreach ((SettlerOrigin origin, int count) in _arrived) {
                writer.Write((byte)origin);
                writer.Write(count);
            }
        }

        private void ReadHistory(SharedReader reader) {
            DeathsCount = reader.ReadInt32();
            for (int i = reader.ReadByte(); i > 0; i--) {
                _arrived[(SettlerOrigin)reader.ReadByte()] = reader.ReadInt32();
            }
        }

        public int Count(Race race) {
            int count = 0;
            foreach (AI.Settler settler in ActiveObjects<AI.Settler>.All) {
                if (settler.Race == race && !settler.Data.Dead) {
                    count++;
                }
            }

            return count;
        }

        public bool HasRoomFor(Race race) => Count(race) < _config.MaxOfRace;
        public int CountArrived(SettlerOrigin origin) => _arrived.GetValueOrDefault(origin);

        public AI.Settler Spawn(Subrace subrace, Vector2Int cell) => Spawn(subrace, cell, SettlerOrigin.Guest);

        public AI.Settler Spawn(Subrace subrace, Vector2Int cell, SettlerOrigin origin) {
            SpeciesConfig species = _config.Get(subrace);
            if (!_network.IsHost || species?.Prefab == null || !HasRoomFor(species.Race)) {
                return null;
            }

            AI.Settler settler = _network.InstantiateAndSpawn(species.Prefab.GetComponent<AI.Settler>(), new Vector3(cell.x, cell.y));
            GiveName(settler);
            Announce(settler, origin);
            return settler;
        }

        public AI.Settler SpawnGuest(Subrace subrace, Vector2Int cell) {
            AI.Settler guest = _network.InstantiateAndSpawn(_config.Get(subrace).Prefab.GetComponent<AI.Settler>(), new Vector3(cell.x, cell.y), s => s.ComeAsGuest());
            GiveName(guest);
            return guest;
        }

        public void Accept(AI.Settler guest) {
            guest.VisitPlace = null;
            guest.StopBeingGuest();
            Announce(guest, SettlerOrigin.Guest);
        }

        private void Announce(AI.Settler settler, SettlerOrigin origin) {
            _sharing.Tell(ArrivedKey, writer => {
                writer.WriteReference(settler);
                writer.Write((byte)origin);
                writer.Write(settler.Data.names.Name);
            });
            Welcome(settler, origin);
        }

        private void Meet(SharedReader reader) {
            AI.Settler settler = SettlerSharing.FindReady(reader);
            if (settler == null) {
                reader.MarkIncomplete();
                return;
            }

            SettlerOrigin origin = (SettlerOrigin)reader.ReadByte();
            settler.Data.names.Name = reader.ReadString();
            Welcome(settler, origin);
        }

        private void Welcome(AI.Settler settler, SettlerOrigin origin) {
            _arrived[origin] = CountArrived(origin) + 1;
            Arrived?.Invoke(settler);
        }

        public void GiveName(AI.Settler settler) {
            settler.Data.names.Name = _names.Take();
        }

        public void ReportDeath(AI.Settler settler, AI.DeathCause cause) {
            // Чужой: его смерть в счёт поселения не идёт
            if (settler.IsGuest) {
                return;
            }

            DeathsCount++;
            Died?.Invoke(settler);
        }
    }
}
