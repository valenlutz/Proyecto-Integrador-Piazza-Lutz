using System;
using IncrementalExplosions.Presenters;
using UnityEngine;

namespace IncrementalExplosions.Views
{
    /// <summary>
    /// MonoBehaviour frame ticker that drives <see cref="ExecutePresenter.Tick(float)"/> in Update.
    /// </summary>
    public class GameLoopExecute : MonoBehaviour
    {
        private ExecutePresenter _executePresenter;

        public void Initialize(ExecutePresenter executePresenter)
        {
            _executePresenter = executePresenter ?? throw new ArgumentNullException(nameof(executePresenter));
        }

        private void Update()
        {
            _executePresenter?.Tick(Time.deltaTime);
        }
    }
}
