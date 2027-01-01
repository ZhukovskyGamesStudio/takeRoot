using System.Collections.Generic;
using UnityEngine;

namespace AI {
	public class Line : MonoBehaviour {
		[SerializeField]private LineRenderer _lineRenderer;
		public void SetPoints(List<Vector3> points) {
			_lineRenderer.positionCount = points.Count;
			for (int i = 0; i < points.Count; i++) {
				_lineRenderer.SetPosition(i, points[i]);
			}
		}
	}
}
