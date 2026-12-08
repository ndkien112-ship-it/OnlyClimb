using UnityEngine;

// Script đánh dấu "đây là Bệ Đích".
// Việc phát hiện chạm đích, dừng timer, bật pháo hoa và chuyển scene
// do PlayerGoalDetector (gắn trên Player) xử lý, để tránh chuyển scene 2 lần.
public class GoalCheck : MonoBehaviour
{
    public string nextSceneName = "Level 2"; // giữ lại để không mất giá trị đã set trong prefab
}
