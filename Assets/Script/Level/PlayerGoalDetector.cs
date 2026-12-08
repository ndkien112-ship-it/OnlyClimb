using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerGoalDetector : MonoBehaviour
{
    public string nextSceneName = "Level 2";
    public float delayTime = 3.0f;
    public int levelCompleteBonus = 50; // Gold thưởng khi cán đích
    private bool isLevelCompleted = false;

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (isLevelCompleted) return;

        // Kiểm tra đúng Bệ Đích
        if (hit.gameObject.CompareTag("Goal") || hit.gameObject.GetComponent<GoalCheck>() != null || hit.gameObject.name.Contains("Goal"))
        {
            // hit.normal.y > 0.7f đảm bảo nhân vật đang đứng/đáp từ TRÊN MẶT BỆ xuống
            if (hit.normal.y > 0.7f)
            {
                StartCoroutine(CompleteLevelRoutine(hit.gameObject));
            }
        }
    }

    IEnumerator CompleteLevelRoutine(GameObject goalObject)
    {
        isLevelCompleted = true;

        // Dừng đồng hồ đếm giờ ngay khi cán đích
        if (GameManagerUI.instance != null)
        {
            GameManagerUI.instance.StopTimer();
        }

        // Thưởng Gold khi qua màn
        if (CurrencyManager.Instance != null)
        {
            CurrencyManager.Instance.AddGold(levelCompleteBonus);
        }

                // Pháo hoa bằng code
        FireworksShow.Launch(goalObject.transform.position);

        Debug.Log("CHÚC MỪNG! BẠN ĐÃ ĐÁP CHÂN LÊN BỆ ĐÍCH!");

        yield return new WaitForSeconds(delayTime);

        SceneManager.LoadScene(nextSceneName);
    }
}