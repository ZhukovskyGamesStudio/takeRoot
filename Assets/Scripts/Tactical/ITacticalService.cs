using System;
using System.Collections.Generic;
using UnityEngine;

public interface ITacticalService : IService {
	
	public Action OnTacticalChanged { get; set; }

	// Куда пришёлся приказ по правой кнопке и получилось ли его отдать
	public Action<Vector2, bool> OnOrderGiven { get; set; }
	public void SetTacticalForSelectedSettlers(bool isOn);
}