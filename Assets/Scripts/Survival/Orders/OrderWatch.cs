using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Survival {
    // Красит красным приказы, до которых не дойти, и объясняет, что мешает. Приказ остаётся: откроют дверь, и его выполнят.
    // Реестр приказов есть только у хоста, поэтому у клиента рамки остаются белыми
    public class OrderWatch : IUpdatable, IDisposable {
        private const float Period = 1f;

        private readonly IUpdateService _update;
        private readonly ICommandService _commands;
        private readonly INotificationsService _notifications;
        private readonly INetworkService _network;
        private readonly IJobCommandsInputHandlerService _input;
        private readonly OrderReach _reach;
        private float _nextCheck;

        public OrderWatch(IUpdateService update, ICommandService commands, INotificationsService notifications, INetworkService network,
            IJobCommandsInputHandlerService input, OrderReach reach) {
            _update = update;
            _commands = commands;
            _notifications = notifications;
            _network = network;
            _input = input;
            _reach = reach;
            _update.Register(this);
            _input.OnOrdered += Explain;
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

        private void Explain(IReadOnlyList<CommandTarget> targets) {
            _reach.Refresh();
            List<CommandTarget> ordered = targets.Where(t => t != null && t.Data.HasJob).ToList();
            List<CommandTarget> unreachable = ordered.Where(t => !_reach.CanReach(t, _network.MyRace.Value)).ToList();
            foreach (CommandTarget target in unreachable) {
                target.SetBlocked(true);
                target.ShowUnreachable();
            }

            if (unreachable.Count == 0) {
                return;
            }

            string reason = Localization.Get(_reach.GetObstacle(unreachable[0]));
            string message = ordered.Count == 1
                ? Localization.Get("Не дойти: {0}", reason)
                : Localization.Get("Не дойти до {0} из {1}: {2}", unreachable.Count, ordered.Count, reason);
            _notifications.Show(NotificationType.Warning, message, unreachable[0].transform.position, "Приказ остаётся: как только путь откроется, его выполнят");
        }

        public void Dispose() {
            _update.Unregister(this);
            _input.OnOrdered -= Explain;
        }
    }
}
