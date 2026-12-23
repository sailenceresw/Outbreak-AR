using System;
using System.Collections;
using Unity.Notifications;
using UnityEngine;
using UnityEngine.Scripting;

// the game never names this assembly, so the build has to be told to keep it
[assembly: AlwaysLinkAssembly]

// Unity's Mobile Notifications. Compiled only when com.unity.mobile.notifications is installed.
[Preserve]
public class PhoneReminders : MonoBehaviour, IReminders
{
    bool ready;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void SignIn()
    {
        GameObject holder = new GameObject("PhoneReminders");
        DontDestroyOnLoad(holder);
        KitServices.Reminders = holder.AddComponent<PhoneReminders>();
    }

    // late, so a phone is told nothing about notifications until the player wants one
    void GetReady()
    {
        if (ready) return;
        ready = true;
        NotificationCenterArgs args = NotificationCenterArgs.Default;
        args.AndroidChannelId = "voicemail";
        args.AndroidChannelName = "Daily voicemail";
        args.AndroidChannelDescription = "One message a day when a voicemail is waiting";
        NotificationCenter.Initialize(args);
    }

    public void Ask(Action<bool> answered)
    {
        GetReady();
        StartCoroutine(Asking(answered));
    }

    IEnumerator Asking(Action<bool> answered)
    {
        NotificationsPermissionRequest request = NotificationCenter.RequestPermission();
        yield return request;
        answered(request.Status == NotificationsPermissionStatus.Granted);
    }

    public void Schedule(string title, string text, DateTime when)
    {
        Clear();
        NotificationCenter.ScheduleNotification(new Notification { Title = title, Text = text }, new NotificationDateTimeSchedule(when));
    }

    public void Clear()
    {
        GetReady();
        NotificationCenter.CancelAllScheduledNotifications();
        NotificationCenter.CancelAllDeliveredNotifications();
    }
}
