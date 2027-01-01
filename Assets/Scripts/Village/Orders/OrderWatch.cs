using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Survival {
    // Красит красным приказы, до которых не дойти, и объясняет, что мешает. Приказ остаётся: откроют дверь, и его выполнят.
    // Реестр приказов есть только у хоста: он и проверяет дорогу, в том числе по просьбе второго игрока
    public class OrderWatch : IUpdatable, IDisposable {
        private const float Period = 1f;
        private const string ExplainKey = "explain orders", UnreachableKey = "orders unreachable";

        private readonly IUpdateService _update;
        private readonly ICommandService _commands;
        private readonly INotificationsService _notifications;
        private readonly INetworkService _network;
        private readonly IJobCommandsInputHandlerService _input;
        private readonly OrderReach _reach;
        private readonly ISharingService _sharing;
        private float _nextCheck;

        public OrderWatch(IUpdateService update, ICommandService commands, INotificationsService notifications, INetworkService network,
            IJobCommandsInputHandlerService input, OrderReach reach, ISharingService sharing) {
            _update = update;
            _commands = commands;
            _notifications = notifications;
            _network = network;
            _input = input;
            _reach = reach;
            _sharing = sharing;
            _update.Register(this);
            _input.OnOrdered += OnOrdered;
            _sharing.Answer(ExplainKey, (race, reader) => Explain(ReadTargets(reader), race));
            _sharing.Listen(UnreachableKey, reader => ReadTargets(reader).ForEach(t => t.ShowUnreachable()));
        }

        public void Update() {
            if (!_network.IsHost || Time.unscaledTime < _nextCheck) {
                return;
            }

            _nextCheck = Time.unscaledTime + Period;
            _reach.Refresh();
            foreach (CommandTarget target in _commands.JobTargets.Values) {
                target.SetBlocked(!_reach.CanReach(target, target.Data.RacePlacedBy));
            }
        }

        private void OnOrdered(IReadOnlyList<CommandTarget> targets) {
            if (_network.IsHost) {
                Explain(targets, _network.MyRace.Value);
            } else {
                _sharing.Ask(ExplainKey, w => WriteTargets(w, targets));
            }
        }

        private static void WriteTargets(SharedWriter writer, IReadOnlyList<CommandTarget> targets) {
            writer.Write(targets.Count);
            foreach (CommandTarget target in targets) {
                writer.WriteReference(target);
            }
        }

        // Пока просьба шла, предмет могли доломать
        private static List<CommandTarget> ReadTargets(SharedReader reader) {
            int count = reader.ReadInt32();
            List<CommandTarget> targets = new();
            for (int i = 0; i < count; i++) {
                if (reader.ReadReference<CommandTarget>() is { } target && target != null) {
                    targets.Add(target);
                }
            }

            return targets;
        }

        private void Explain(IReadOnlyList<CommandTarget> targets, Race race) {
            _reach.Refresh();
            List<CommandTarget> ordered = targets.Where(t => t != null && t.Data.HasJob).ToList();
            List<CommandTarget> unreachable = ordered.Where(t => !_reach.CanReach(t, race)).ToList();
            foreach (CommandTarget target in unreachable) {
                target.SetBlocked(true);
                if (race == _network.MyRace.Value) {
                    target.ShowUnreachable();
                }
            }

            if (unreachable.Count == 0) {
                return;
            }

            if (race != _network.MyRace.Value) {
                _sharing.Tell(UnreachableKey, w => WriteTargets(w, unreachable));
            }

            string reason = Localization.Get(_reach.GetObstacle(unreachable[0]));
            string message = ordered.Count == 1
                ? Localization.Get("Не дойти: {0}", reason)
                : Localization.Get("Не дойти до {0} из {1}: {2}", unreachable.Count, ordered.Count, reason);
            _notifications.Show(NotificationType.Warning, message, unreachable[0].transform.position, "Приказ остаётся: как только путь откроется, его выполнят", race);
        }

        public void Dispose() {
            _update.Unregister(this);
            _input.OnOrdered -= OnOrdered;
        }
    }
}
