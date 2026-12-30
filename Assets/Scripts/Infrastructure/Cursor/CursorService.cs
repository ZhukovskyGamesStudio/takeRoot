using UnityEngine;

public class CursorService : ICursorService {
	private readonly IUpdateService _update;
	private readonly IInputService _input;
	private readonly CursorIcon _cursorIcon;

	public CursorService(IInputService input, CursorIcon cursorIcon) {
		_input = input;
		_cursorIcon = cursorIcon;
		_cursorIcon.Init(_input);
	}
	public void SetCursorIcon(Sprite icon) {
		_cursorIcon.Icon = icon;
	}

	public void SetDefaultCursorIcon() {
		_cursorIcon.Icon = null;
	}

	public void SetToolCursor(JobType tool) {
		CursorManager.ChangeCursor(tool switch {
			JobType.Search => CursorType.Search,
			JobType.Destroy or JobType.BreakDoor => CursorType.Destroy,
			JobType.Water => CursorType.Water,
			JobType.Transport or JobType.Clean => CursorType.Transport,
			JobType.Explore => CursorType.Explore,
			JobType.Cancel => CursorType.Cancel,
			_ => CursorType.Normal
		});
	}

	public void Dispose() {
	}
}