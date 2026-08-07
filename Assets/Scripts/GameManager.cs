using UnityEngine;
using UnityEngine.InputSystem;

public class GameManager : MonoBehaviour
{
    RopeSystem rope;
    bool showedClear;

    public void Bind(RopeSystem ropeSystem)
    {
        rope = ropeSystem;
    }

    void Update()
    {
        if (rope != null && rope.IsCleared && !showedClear)
            showedClear = true;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
    }

    void OnGUI()
    {
        float w = Screen.width;
        GUIStyle title = new GUIStyle(GUI.skin.label)
        {
            fontSize = 22,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.UpperCenter
        };
        GUIStyle body = new GUIStyle(GUI.skin.label)
        {
            fontSize = 16,
            alignment = TextAnchor.UpperCenter
        };
        GUIStyle clearStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 48,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        clearStyle.normal.textColor = new Color(0.2f, 0.85f, 0.35f);

        GUI.Label(new Rect(0, 12, w, 30), "ROPE", title);
        GUI.Label(new Rect(0, 40, w, 24), "P1: WASD   P2: Arrow Keys   R: Restart", body);
        GUI.Label(new Rect(0, 64, w, 24), "Unwrap the rope from the circle until it is a straight line.", body);

        if (rope != null && !rope.IsCleared)
        {
            float turns = Mathf.Abs(rope.WrapAngle) / (Mathf.PI * 2f);
            string state = rope.IsWrapped
                ? $"Verlet rope · wrapped ~ {turns:0.00} turns"
                : "Unwrapped — pull apart until the rope is a straight line!";
            GUI.Label(new Rect(0, 92, w, 24), state, body);
        }

        if (showedClear)
            GUI.Label(new Rect(0, Screen.height * 0.5f - 40, w, 80), "CLEAR!", clearStyle);
    }
}
