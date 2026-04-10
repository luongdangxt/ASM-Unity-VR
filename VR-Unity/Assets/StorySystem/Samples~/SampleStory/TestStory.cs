using System.Collections;
using UnityEngine;
using DanielLuong.StorySystem.Core;

/// <summary>
/// Script test đơn giản: tự load SampleStory khi Start.
/// Giờ chỉ cần có StorySystemController trên Scene.
/// </summary>
public class TestStory : MonoBehaviour
{
    void Start()
    {
        // Delay để đảm bảo StoryPlayerUI đã subscribe xong
        StartCoroutine(LoadDelayed());
    }

    private IEnumerator LoadDelayed()
    {
        yield return null;
        yield return null;

        if (StorySystemController.Instance == null)
        {
            Debug.LogError("Không tìm thấy StorySystemController trong Scene! Vui lòng gắn StorySystemController vào một GameObject.");
            yield break;
        }

        StorySystemController.Instance.LoadStoryById("SampleStory");
    }
}
