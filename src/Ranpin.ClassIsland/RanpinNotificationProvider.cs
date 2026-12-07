using Avalonia.Threading;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Core.Abstractions.Services.NotificationProviders;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Enums.Notification;
using ClassIsland.Core.Models.Notification;
using ClassIsland.Shared;
using ClassIsland.Shared.Enums;
using ClassIsland.Shared.Models.Profile;

namespace Ranpin.ClassIsland;

[NotificationProviderInfo(
    "6D2F7E4A-9B1C-4F3D-8A5E-2C7B1D9E4F60",
    "Ranpin 点名",
    "PackIconKind.Flash",
    "在 ClassIsland 中显示 Ranpin 的闪抽结果。")]
[NotificationChannelInfo(
    "8A4C1E2B-7D3F-4A6C-9B5E-1F8D2C7A3E40",
    "Ranpin 点名",
    "",
    "Ranpin 闪抽结果通知。")]
public class RanpinNotificationProvider : NotificationProviderBase
{
    private static readonly Guid ChannelId = new("8A4C1E2B-7D3F-4A6C-9B5E-1F8D2C7A3E40");
    private readonly BridgeServer _server;
    private NotificationRequest? _currentRequest;
    private NotificationRequest? _lastShownRequest;

    public RanpinNotificationProvider()
    {
        _server = new BridgeServer(this);
        _server.Start();
    }

    public ClassIslandStatus GetStatus()
    {
        try
        {
            // 档案/课表服务偶尔会卡住；不能让文件桥接线程无限等待，否则后续请求全部卡死。
            var operation = Dispatcher.UIThread.InvokeAsync(BuildStatus);
            if (!operation.GetTask().Wait(1500))
            {
                PluginLog.Write("GetStatus timeout");
                return new ClassIslandStatus { Ok = false, Error = "ClassIsland 状态读取超时" };
            }

            return operation.Result;
        }
        catch (Exception ex)
        {
            PluginLog.Write("GetStatus failed: " + ex);
            return new ClassIslandStatus { Ok = false, Error = ex.Message };
        }
    }

    private static ClassIslandStatus BuildStatus()
    {
        var lessons = IAppHost.GetService<ILessonsService>();
        if (lessons == null)
        {
            return new ClassIslandStatus { Ok = false, Error = "ClassIsland 课程服务不可用" };
        }

        var state = lessons.CurrentState;
        var item = lessons.CurrentTimeLayoutItem;
        var breaking = state == TimeState.Breaking;
        var status = new ClassIslandStatus
        {
            Ok = true,
            IsBreaking = breaking,
            State = state.ToString(),
            CurrentStart = FormatTime(item.StartTime),
            CurrentEnd = FormatTime(item.EndTime),
            BreakKey = breaking
                ? $"{DateTime.Today:yyyyMMdd}-{item.StartTime:hh\\:mm}-{item.EndTime:hh\\:mm}"
                : "",
            Current = breaking
                ? item.BreakNameText
                : lessons.CurrentSubject?.Name ?? "",
            NextClass = lessons.NextClassSubject?.Name ?? "",
            NextClassStart = FormatTime(lessons.NextClassTimeLayoutItem.StartTime),
            PlanName = lessons.CurrentClassPlan?.Name ?? "",
            TimerRunning = lessons.IsTimerRunning,
            ClassPlanEnabled = lessons.IsClassPlanEnabled
        };

        var profile = IAppHost.GetService<IProfileService>()?.Profile;
        if (profile != null)
        {
            status.Subjects = profile.Subjects.Values
                .Select(subject => subject.Name)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(name => name, StringComparer.CurrentCulture)
                .ToList();
        }

        var classPlan = lessons.CurrentClassPlan;
        var layouts = classPlan?.TimeLayout?.Layouts;
        if (layouts != null)
        {
            var classes = classPlan?.Classes;
            foreach (var layout in layouts)
            {
                var subjectName = "";
                if (profile != null && classes != null)
                {
                    var classInfo = classes.FirstOrDefault(info =>
                        info.CurrentTimeLayoutItem.StartTime == layout.StartTime &&
                        info.CurrentTimeLayoutItem.EndTime == layout.EndTime);
                    if (classInfo != null &&
                        profile.Subjects.TryGetValue(classInfo.SubjectId, out var subject))
                    {
                        subjectName = subject.Name;
                    }
                }

                status.Schedule.Add(new ClassIslandScheduleItem
                {
                    Start = FormatTime(layout.StartTime),
                    End = FormatTime(layout.EndTime),
                    Type = layout.TimeType switch
                    {
                        0 => "上课",
                        1 => "课间",
                        2 => "分割线",
                        3 => "行动",
                        _ => "未知"
                    },
                    Name = layout.BreakNameText,
                    Subject = subjectName
                });
            }
        }

        if (status.Subjects.Count == 0)
        {
            status.Subjects = status.Schedule
                .Select(item => item.Subject)
                .Append(status.Current)
                .Append(status.NextClass)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        return status;
    }

    private static string FormatTime(TimeSpan time) =>
        time.ToString(@"hh\:mm");

    public bool ShowContent(string content, int durationSeconds)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return false;
        }

        var shown = false;
        try
        {
            Dispatcher.UIThread.Invoke(() =>
            {
                try
                {
                    // 连续闪抽时立刻结束上一条提醒，避免排队等待。
                    try
                    {
                        _currentRequest?.Cancel();
                    }
                    catch
                    {
                        // 上一条可能已经结束。
                    }

                    var request = new NotificationRequest
                    {
                        ChannelId = ChannelId,
                        MaskContent = NotificationContent.CreateTwoIconsMask(content, factory: x =>
                        {
                            x.Duration = TimeSpan.FromSeconds(Math.Clamp(durationSeconds, 1, 30));
                        }),
                        RequestNotificationSettings = new global::ClassIsland.Shared.Models.Notification.NotificationSettings
                        {
                            IsSettingsEnabled = true,
                            IsNotificationEnabled = true,
                            IsSpeechEnabled = false,
                            IsNotificationEffectEnabled = true,
                            IsNotificationSoundEnabled = false,
                            IsNotificationTopmostEnabled = false
                        }
                    };

                    _currentRequest = request;
                    _lastShownRequest = request;
                    request.Completed += (_, _) =>
                    {
                        if (ReferenceEquals(_currentRequest, request))
                        {
                            _currentRequest = null;
                        }
                    };
                    request.Canceled += (_, _) =>
                    {
                        if (ReferenceEquals(_currentRequest, request))
                        {
                            _currentRequest = null;
                        }
                    };

                    ShowNotification(request);
                    shown = true;
                    PluginLog.Write("notification requested: " + content);
                }
                catch (Exception ex)
                {
                    PluginLog.Write("ShowNotification failed: " + ex);
                }
            });
        }
        catch (Exception ex)
        {
            PluginLog.Write("dispatcher failed: " + ex);
        }

        return shown;
    }

    public async Task<bool> ShowContentAndWaitAsync(
        string content,
        int durationSeconds,
        int timeoutMs = 4500)
    {
        if (!ShowContent(content, durationSeconds))
        {
            return false;
        }

        var request = _lastShownRequest;
        if (request == null)
        {
            return false;
        }

        var deadline = DateTime.UtcNow.AddMilliseconds(Math.Max(500, timeoutMs));
        while (DateTime.UtcNow < deadline)
        {
            // State.Playing 表示 ClassIsland 的提醒消费者已经接手并开始播放，
            // 比 ShowNotification 入队成功更接近“通知已发出”。
            if (request.State == NotificationState.Playing)
            {
                return true;
            }

            if (request.State is NotificationState.Completed or NotificationState.Cancelled)
            {
                return false;
            }

            await Task.Delay(25).ConfigureAwait(false);
        }

        return false;
    }
}
