// Отклик на нажатие (:active в style.css): любая кнопка под пальцем чуть сжимается и возвращается, когда палец отпущен.
// В веб-версии так ведут себя кнопки, плитки героев, строки лавки, вкладки и значки; без этого нажатия казались «глухими».
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Fitil.Game
{
    [DefaultExecutionOrder(-2000)]   // раньше обработки нажатий: кнопка возвращает размер до того, как сработает её действие
    public sealed class PressFx : MonoBehaviour
    {
        Transform held;
        Vector3 home;
        readonly List<RaycastResult> hits = new List<RaycastResult>();

        void Update()
        {
            if (Input.GetMouseButtonDown(0)) Down();
            else if (held && !Input.GetMouseButton(0)) Up();
        }

        void Down()
        {
            Up();
            var es = EventSystem.current;
            if (!es) return;
            hits.Clear();
            es.RaycastAll(new PointerEventData(es) { position = Input.mousePosition }, hits);
            if (hits.Count == 0) return;
            var b = hits[0].gameObject.GetComponentInParent<Button>();
            if (!b || !b.interactable) return;
            var rt = b.transform as RectTransform;
            if (!rt) return;
            held = rt;
            home = rt.localScale;
            // широкие кнопки сжимаются слабее (.btn, .enc), значки и плитки сильнее (.relic, #gear)
            var k = rt.rect.width > 150 ? 0.97f : 0.94f;
            rt.localScale = new Vector3(home.x * k, home.y * k, home.z);
        }

        void Up()
        {
            if (held) held.localScale = home;
            held = null;
        }

        void OnDisable() => Up();
    }
}
