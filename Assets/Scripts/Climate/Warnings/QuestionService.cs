using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Survival {
    // Вопросы и их сроки ведёт хост, второй игрок видит свои и просит хоста принять ответ
    public class QuestionService : IQuestionService, IUpdatable {
        private const string AnswerKey = "answer question";
        private const float Interval = 0.25f;

        private readonly IPlayerService _player;
        private readonly ISharingService _sharing;
        private readonly IUpdateService _update;
        private readonly GameClock _clock;
        private readonly List<Question> _questions = new();
        private readonly List<Question> _shown = new();
        private float _nextCheck;
        private int _lastId;

        public event Action<Question> Appeared;
        public event Action<Question> Gone;

        public QuestionService(IPlayerService player, ISharingService sharing, IUpdateService update, GameClock clock) {
            _player = player;
            _sharing = sharing;
            _update = update;
            _clock = clock;
            _sharing.Share("questions", Write, Read, Interval);
            _sharing.Answer(AnswerKey, OnAnswer);
            _update.Register(this);
        }

        public void Ask(Question question, float hours) {
            question.Id = ++_lastId;
            question.Deadline = _clock.Hours + hours;
            _questions.Add(question);
        }

        public void Withdraw(Question question) => _questions.Remove(question);

        public void Answer(Question question, int answer) {
            _sharing.Ask(AnswerKey, writer => {
                writer.Write(question.Id);
                writer.Write((byte)answer);
            });
        }

        private void OnAnswer(Race race, SharedReader reader) {
            int id = reader.ReadInt32(), answer = reader.ReadByte();
            Question question = _questions.Find(q => q.Id == id);
            if (question != null && answer < question.Answers.Count && (DevFlags.IsFakeOnline || question.To == race)) {
                Close(question, answer);
            }
        }

        private void Close(Question question, int answer) {
            _questions.Remove(question);
            question.OnAnswered(answer);
        }

        public void Update() {
            if (Time.unscaledTime < _nextCheck) {
                return;
            }

            _nextCheck = Time.unscaledTime + Interval;
            if (_player.IsHost) {
                foreach (Question late in _questions.Where(q => _clock.Hours >= q.Deadline).ToList()) {
                    Close(late, late.DefaultAnswer);
                }
            }

            foreach (Question gone in _shown.Where(q => !_questions.Contains(q) || !IsMine(q)).ToList()) {
                _shown.Remove(gone);
                Gone?.Invoke(gone);
            }

            foreach (Question question in _questions.Where(q => IsMine(q) && !_shown.Contains(q)).ToList()) {
                _shown.Add(question);
                Appeared?.Invoke(question);
            }
        }

        private bool IsMine(Question question) => DevFlags.IsFakeOnline || question.To == _player.MyRace.Value;

        private void Write(SharedWriter writer) {
            writer.Write((byte)_questions.Count);
            foreach (Question question in _questions) {
                writer.Write(question.Id);
                writer.Write((byte)question.To);
                Phrase.Write(writer, question.Line);
                Phrase.Write(writer, question.Title);
                Phrase.Write(writer, question.Text);
                writer.Write(question.Deadline);
                writer.Write(question.Portrait);
                writer.Write((byte)question.Marks.Count);
                foreach (QuestionMark mark in question.Marks) {
                    writer.Write(mark.Icon);
                    Phrase.Write(writer, mark.Name);
                    Phrase.Write(writer, mark.Hint);
                }

                writer.Write((byte)question.Answers.Count);
                foreach (Phrase answer in question.Answers) {
                    Phrase.Write(writer, answer);
                }
            }
        }

        private void Read(SharedReader reader) {
            List<Question> known = new(_questions);
            _questions.Clear();
            for (int count = reader.ReadByte(); count > 0; count--) {
                Question question = new() {
                    Id = reader.ReadInt32(), To = (Race)reader.ReadByte(), Line = Phrase.Read(reader), Title = Phrase.Read(reader), Text = Phrase.Read(reader),
                    Deadline = reader.ReadSingle(), Portrait = reader.ReadString()
                };
                question.Marks = Enumerable.Range(0, reader.ReadByte()).Select(_ => new QuestionMark { Icon = reader.ReadString(), Name = Phrase.Read(reader), Hint = Phrase.Read(reader) }).ToList();
                question.Answers = Enumerable.Range(0, reader.ReadByte()).Select(_ => Phrase.Read(reader)).ToList();
                _questions.Add(known.Find(q => q.Id == question.Id) ?? question);
            }
        }

        public void Dispose() {
            _update.Unregister(this);
        }
    }
}
