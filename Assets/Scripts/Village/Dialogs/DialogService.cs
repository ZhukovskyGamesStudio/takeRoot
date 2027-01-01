using System;
using System.Collections.Generic;
using System.Linq;

namespace Survival {
    // Вопросы игрокам. Вдвоём окно открыто у обоих, и общий вопрос решён, когда оба выбрали одно и то же
    public class DialogService : IDialogService, IDisposable {
        private const string SharedKey = "dialog", AnswerKey = "dialog answer";
        private const float ShareInterval = 0.2f;

        private readonly Queue<SurvivalDialog> _waiting = new();
        private readonly Dictionary<Race, int> _answers = new();
        private readonly ITimeScaleService _time;
        private readonly INetworkService _network;
        private readonly IPartnerService _partner;
        private readonly ISharingService _sharing;

        // По номеру хост отличает ответ на это окно от опоздавшего ответа на прошлое
        private int _number;

        // Личное окно игрок уже закрыл и ждёт второго
        private bool _isHidden;

        public SurvivalDialog Current { get; private set; }
        public event Action<SurvivalDialog> Shown;
        public event Action Closed;
        public event Action AnswersChanged;
        public event Action ExitChosen;

        public DialogService(ITimeScaleService time, INetworkService network, IPartnerService partner, ISharingService sharing) {
            _time = time;
            _network = network;
            _partner = partner;
            _sharing = sharing;
            sharing.Share(SharedKey, Write, Read, ShareInterval);
            sharing.Answer(AnswerKey, (race, reader) => Accept(race, reader.ReadInt32(), reader.ReadInt32()));
            partner.Left += OnPartnerLeft;
        }

        public void Dispose() {
            _partner.Left -= OnPartnerLeft;
        }

        public void Show(SurvivalDialog dialog) {
            if (!_network.IsHost) {
                return;
            }

            _waiting.Enqueue(dialog);
            if (Current == null) {
                ShowNext();
            }
        }

        public int? GetAnswer(Race race) => _answers.TryGetValue(race, out int answer) ? answer : null;

        public void Choose(int answer) {
            if (Current == null || _isHidden) {
                return;
            }

            // У хоста просьба выполнится сразу, и окна уже не будет
            bool isExit = Current.ExitAnswer == answer, isPersonal = Current.IsPersonal;
            _sharing.Ask(AnswerKey, w => {
                w.Write(_number);
                w.Write(answer);
            });
            if (isPersonal) {
                Hide();
            }

            if (isExit) {
                ExitChosen?.Invoke();
            }
        }

        private void Accept(Race race, int number, int answer) {
            if (Current == null || number != _number || answer < 0 || answer >= Current.Answers.Length) {
                return;
            }

            _answers[race] = answer;
            if (IsDecided()) {
                Decide(answer);
            } else {
                AnswersChanged?.Invoke();
            }
        }

        private bool IsDecided() {
            if (!_partner.HasPartner) {
                return true;
            }

            return _answers.Count > 1 && (Current.IsPersonal || _answers.Values.Distinct().Count() == 1);
        }

        private void Decide(int answer) {
            SurvivalDialog dialog = Current;
            Hide();
            Current = null;
            _time.Release();
            dialog.OnAnswer?.Invoke(answer);
            if (Current == null && _waiting.Count > 0) {
                ShowNext();
            }
        }

        private void Hide() {
            if (!_isHidden) {
                _isHidden = true;
                Closed?.Invoke();
            }
        }

        // Второй не ответит: решает оставшийся, и уже выбранное им в силе
        private void OnPartnerLeft() {
            Race mine = _network.MyRace.Value;
            _answers.Remove(mine.GetOther());
            if (!_network.IsHost || Current == null) {
                return;
            }

            if (GetAnswer(mine) is { } answer) {
                Decide(answer);
            } else {
                AnswersChanged?.Invoke();
            }
        }

        private void ShowNext() {
            _number++;
            _answers.Clear();
            // Пауза игрока стоит заряда машины времени, а эта нет
            _time.Hold();
            Open(_waiting.Dequeue());
        }

        private void Open(SurvivalDialog dialog) {
            Current = dialog;
            _isHidden = false;
            Shown?.Invoke(dialog);
        }

        private void Write(SharedWriter writer) {
            writer.Write(_number);
            writer.Write(Current != null);
            if (Current == null) {
                return;
            }

            Phrase.Write(writer, Current.Title);
            Phrase.Write(writer, Current.Text);
            writer.Write((byte)Current.Answers.Length);
            foreach (Phrase answer in Current.Answers) {
                Phrase.Write(writer, answer);
            }

            writer.Write(Current.ExitAnswer ?? -1);
            writer.Write((byte)_answers.Count);
            foreach ((Race race, int answer) in _answers) {
                writer.Write((byte)race);
                writer.Write(answer);
            }
        }

        private void Read(SharedReader reader) {
            int number = reader.ReadInt32();
            if (Current != null && number != _number) {
                CloseShared();
            }

            _number = number;
            if (!reader.ReadBoolean()) {
                CloseShared();
                return;
            }

            SurvivalDialog dialog = new() { Title = Phrase.Read(reader), Text = Phrase.Read(reader), Answers = new Phrase[reader.ReadByte()] };
            for (int i = 0; i < dialog.Answers.Length; i++) {
                dialog.Answers[i] = Phrase.Read(reader);
            }

            int exit = reader.ReadInt32();
            dialog.ExitAnswer = exit < 0 ? null : exit;
            _answers.Clear();
            int count = reader.ReadByte();
            for (int i = 0; i < count; i++) {
                Race race = (Race)reader.ReadByte();
                _answers[race] = reader.ReadInt32();
            }

            if (Current == null) {
                Open(dialog);
            }

            AnswersChanged?.Invoke();
        }

        private void CloseShared() {
            if (Current != null) {
                Hide();
                Current = null;
            }
        }
    }
}
