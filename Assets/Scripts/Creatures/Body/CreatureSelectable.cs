using CodeBase.Services;
using UnityEngine;

namespace Survival {
    // Карточка по клику: кто это и чем занят
    public class CreatureSelectable : Selectable {
        private Creature _creature;
        private MainInfoData _info;
        private CreatureState _shown;
        private IFogOfWarService _fog;

        private Creature Creature => _creature ??= GetComponent<CreatureBody>().Creature;
        // Занялся другим, чем написано на карточке
        public bool HasNews => Creature.State != _shown;
        public override bool IsVisible => (_fog ??= ServiceLocator.Container.Single<IFogOfWarService>()).IsOpened(Creature.Cell);

        public override object GetData(Race race) {
            if (_info == null) {
                _info = ScriptableObject.CreateInstance<MainInfoData>();
                _info.Name = Creature.Config.Name;
                _info.Icon = Creature.Config.Icon;
            }

            _shown = Creature.State;
            _info.Description = _shown.GetText();
            return new InfoDataCombined { MainInfoData = _info };
        }

        private void OnDestroy() {
            Destroy(_info);
        }
    }
}
