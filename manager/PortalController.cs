using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace FilePortalManager
{
    public enum PortalState
    {
        Stopped,
        Starting,
        Running,
        Stopping,
        External,
        Occupied,
        Error
    }

    public sealed class IndexSummary
    {
        public IndexSummary()
        {
        }

        internal IndexSummary(long files, long folders, long bytes, long coreFiles, long errors, DateTime generatedAt)
        {
            Files = files;
            Folders = folders;
            Bytes = bytes;
            CoreFiles = coreFiles;
            Errors = errors;
            GeneratedAt = generatedAt;
        }

        public long Files { get; internal set; }
        public long Folders { get; internal set; }
        public long Bytes { get; internal set; }
        public long CoreFiles { get; internal set; }
        public long Errors { get; internal set; }
        public DateTime GeneratedAt { get; internal set; }

        internal IndexSummary Copy()
        {
            return new IndexSummary(Files, Folders, Bytes, CoreFiles, Errors, GeneratedAt);
        }
    }

    public sealed class PortalController : IDisposable
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateJobObject(IntPtr attributes, string name);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetInformationJobObject(IntPtr job, int informationClass, IntPtr information, uint length);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool TerminateJobObject(IntPtr job, uint exitCode);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(
            string fileName,
            uint desiredAccess,
            uint shareMode,
            IntPtr securityAttributes,
            uint creationDisposition,
            uint flagsAndAttributes,
            IntPtr templateFile);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetFinalPathNameByHandle(
            SafeFileHandle file,
            StringBuilder path,
            uint pathLength,
            uint flags);

        [StructLayout(LayoutKind.Sequential)]
        private struct JobBasicLimitInformation
        {
            public long PerProcessUserTimeLimit;
            public long PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize;
            public UIntPtr MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass;
            public uint SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IoCounters
        {
            public ulong ReadOperationCount;
            public ulong WriteOperationCount;
            public ulong OtherOperationCount;
            public ulong ReadTransferCount;
            public ulong WriteTransferCount;
            public ulong OtherTransferCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JobExtendedLimitInformation
        {
            public JobBasicLimitInformation BasicLimitInformation;
            public IoCounters IoInfo;
            public UIntPtr ProcessMemoryLimit;
            public UIntPtr JobMemoryLimit;
            public UIntPtr PeakProcessMemoryUsed;
            public UIntPtr PeakJobMemoryUsed;
        }

        private sealed class IndexRunResult
        {
            public int ExitCode;
            public string Output;
        }

        private const uint JobObjectLimitKillOnJobClose = 0x00002000;
        private const int JobObjectExtendedLimitInformation = 9;
        private const uint FileShareRead = 0x00000001;
        private const uint FileShareWrite = 0x00000002;
        private const uint FileShareDelete = 0x00000004;
        private const uint OpenExisting = 3;
        private const uint FileFlagBackupSemantics = 0x02000000;
        private const int IndexTimeoutMilliseconds = 600000;
        private const int StartupTimeoutSeconds = 90;
        private const int MaximumLogTailBytes = 1024 * 1024;

        private static readonly Task AlreadyCompleted = Task.FromResult(0);

        private readonly object stateLock = new object();
        private readonly object logLock = new object();
        private readonly object launchLock = new object();
        private readonly string projectRoot;
        private readonly string dataDirectory;
        private readonly string logPath;
        private readonly string settingsPath;

        private string sourceRoot;
        private int port;
        private bool autoOpen;
        private bool autoStart;
        private string activeSourceRoot;
        private int activePort;
        private string nodeExecutable;
        private string nodeDisplay;
        private PortalState state;
        private string stateDescription;
        private bool operationBusy;
        private bool indexBusy;
        private bool startupPending;
        private bool stopping;
        private bool ownedPortal;
        private bool closing;
        private bool disposed;
        private DateTime portalStartedAt;
        private DateTime startupDeadline;
        private IndexSummary summary;
        private Process portalProcess;
        private Process indexProcess;
        private IntPtr portalJob;
        private IntPtr indexJob;
        private int operationGeneration;
        private int indexGeneration;
        private int configurationGeneration;
        private Task healthTask;

        public PortalController()
            : this(FindProjectRoot(AppDomain.CurrentDomain.BaseDirectory))
        {
        }

        public PortalController(string root)
        {
            string canonicalRoot;
            string pathError;
            if (!TryResolveFinalDirectory(root, out canonicalRoot, out pathError))
            {
                throw new ArgumentException("门户项目目录无效：" + pathError, "root");
            }

            projectRoot = canonicalRoot;
            dataDirectory = Path.Combine(projectRoot, ".portal-manager");
            logPath = Path.Combine(dataDirectory, "manager.log");
            settingsPath = Path.Combine(dataDirectory, "settings.ini");
            sourceRoot = @"E:\FILE";
            port = 3000;
            activeSourceRoot = sourceRoot;
            activePort = port;
            state = PortalState.Stopped;
            stateDescription = "门户服务已停止";
            portalStartedAt = DateTime.MinValue;
            startupDeadline = DateTime.MinValue;
            summary = new IndexSummary();

            LoadSettings();
            activeSourceRoot = sourceRoot;
            activePort = port;
            nodeExecutable = ResolveNodeExecutable();
            nodeDisplay = BuildNodeDisplay(nodeExecutable);

            IndexSummary loadedSummary;
            string summaryError;
            if (TryReadIndexSummary(out loadedSummary, out summaryError)) summary = loadedSummary;

            AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
        }

        public event EventHandler Changed;
        public event EventHandler LogChanged;

        public string ProjectRoot
        {
            get { return projectRoot; }
        }

        public string SourceRoot
        {
            get { lock (stateLock) return sourceRoot; }
        }

        public bool HasSource
        {
            get { lock (stateLock) return !String.IsNullOrWhiteSpace(sourceRoot); }
        }

        public int Port
        {
            get { lock (stateLock) return port; }
        }

        public bool AutoOpen
        {
            get { lock (stateLock) return autoOpen; }
        }

        public bool AutoStart
        {
            get { lock (stateLock) return autoStart; }
        }

        public string LogPath
        {
            get { return logPath; }
        }

        public string PortalUrl
        {
            get
            {
                lock (stateLock)
                {
                    int displayPort = (ownedPortal || startupPending || stopping) ? activePort : port;
                    return "http://127.0.0.1:" + displayPort.ToString(CultureInfo.InvariantCulture);
                }
            }
        }

        public string NodeDisplay
        {
            get { lock (stateLock) return nodeDisplay; }
        }

        public PortalState State
        {
            get { lock (stateLock) return state; }
        }

        public string StateDescription
        {
            get { lock (stateLock) return stateDescription; }
        }

        public bool IsBusy
        {
            get { lock (stateLock) return operationBusy || indexBusy; }
        }

        public bool IsIndexBusy
        {
            get { lock (stateLock) return indexBusy; }
        }

        public bool OwnedPortal
        {
            get { lock (stateLock) return ownedPortal; }
        }

        public DateTime PortalStartedAt
        {
            get { lock (stateLock) return portalStartedAt; }
        }

        public IndexSummary Summary
        {
            get { lock (stateLock) return summary.Copy(); }
        }

        public Task StartAsync()
        {
            int generation;
            lock (stateLock)
            {
                if (disposed || closing) return AlreadyCompleted;
                if (operationBusy || indexBusy || ownedPortal || state == PortalState.Running ||
                    state == PortalState.Starting || state == PortalState.Stopping ||
                    state == PortalState.External)
                {
                    return AlreadyCompleted;
                }

                operationBusy = true;
                startupPending = false;
                stopping = false;
                operationGeneration++;
                generation = operationGeneration;
                SetStateLocked(PortalState.Starting, "正在刷新只读索引…");
            }
            RaiseChanged();

            return RunBackground(delegate { StartOperationCore(generation); });
        }

        public Task StopAsync(bool restart)
        {
            int generation;
            bool ignoredExternal = false;
            bool shouldStop = false;
            lock (stateLock)
            {
                if (disposed || closing) return AlreadyCompleted;
                if (!ownedPortal)
                {
                    ignoredExternal = state == PortalState.External || state == PortalState.Occupied;
                    generation = 0;
                }
                else
                {
                    if (stopping) return AlreadyCompleted;
                    operationGeneration++;
                    generation = operationGeneration;
                    operationBusy = true;
                    startupPending = false;
                    stopping = true;
                    SetStateLocked(PortalState.Stopping, restart ? "正在重新启动…" : "正在停止门户服务…");
                    shouldStop = true;
                }
            }

            if (!shouldStop)
            {
                if (ignoredExternal) AppendLog("当前端口属于外部进程；为避免误杀，停止请求已忽略。", "警告");
                return AlreadyCompleted;
            }
            RaiseChanged();

            return RunBackground(delegate { StopOperationCore(generation, restart); });
        }

        public Task RefreshIndexAsync()
        {
            int generation;
            string sourceSnapshot;
            lock (stateLock)
            {
                if (disposed || closing || operationBusy || indexBusy) return AlreadyCompleted;
                if (String.IsNullOrWhiteSpace(sourceRoot)) return CreateFaultedTask("请先选择一个索引目录。");
                indexBusy = true;
                indexGeneration++;
                generation = indexGeneration;
                sourceSnapshot = sourceRoot;
            }
            RaiseChanged();

            return RunBackground(delegate { RefreshIndexOperationCore(generation, sourceSnapshot); });
        }

        public Task SelectSourceAsync(string proposedSource)
        {
            string canonicalSource;
            string error;
            if (!TryValidateSource(proposedSource, out canonicalSource, out error)) return CreateFaultedTask(error);

            int generation;
            lock (stateLock)
            {
                if (disposed || closing) return CreateFaultedTask("管理器正在关闭，无法选择目录。");
                if (operationBusy || indexBusy) return CreateFaultedTask("请等待当前操作完成后再选择目录。");
                indexBusy = true;
                indexGeneration++;
                generation = indexGeneration;
            }
            RaiseChanged();
            return RunBackground(delegate { SelectSourceOperationCore(generation, canonicalSource); });
        }

        public Task ResetIndexAsync()
        {
            int generation;
            lock (stateLock)
            {
                if (disposed || closing) return CreateFaultedTask("管理器正在关闭，无法重置索引。");
                if (operationBusy || indexBusy) return CreateFaultedTask("请等待当前操作完成后再重置索引。");
                indexBusy = true;
                indexGeneration++;
                generation = indexGeneration;
            }
            RaiseChanged();
            return RunBackground(delegate { ResetIndexOperationCore(generation); });
        }

        public Task CheckHealthAsync()
        {
            lock (stateLock)
            {
                if (disposed || closing) return AlreadyCompleted;
                if (healthTask != null && !healthTask.IsCompleted) return healthTask;

                int checkedPort = (ownedPortal || startupPending || stopping) ? activePort : port;
                int operationSnapshot = operationGeneration;
                int configurationSnapshot = configurationGeneration;
                healthTask = RunBackground(delegate
                {
                    CheckHealthCore(checkedPort, operationSnapshot, configurationSnapshot);
                });
                return healthTask;
            }
        }

        public bool TrySaveSettings(string newSourceRoot, int newPort, bool newAutoOpen, bool newAutoStart, out string error)
        {
            error = "";
            if (newPort < 1024 || newPort > 65535)
            {
                error = "端口必须在 1024 到 65535 之间。";
                return false;
            }

            string canonicalSource = "";
            if (!String.IsNullOrWhiteSpace(newSourceRoot) &&
                !TryValidateSource(newSourceRoot, out canonicalSource, out error)) return false;

            bool changed = false;
            lock (stateLock)
            {
                if (disposed || closing)
                {
                    error = "管理器正在关闭，无法保存设置。";
                    return false;
                }

                if (String.IsNullOrWhiteSpace(canonicalSource) && !String.IsNullOrWhiteSpace(sourceRoot))
                {
                    error = "请在“文件索引”页面使用“重置索引”解除目录关联。";
                    return false;
                }
                if (!String.IsNullOrWhiteSpace(canonicalSource))
                {
                    string verifiedSource;
                    if (!TryValidateSource(canonicalSource, out verifiedSource, out error)) return false;
                    canonicalSource = verifiedSource;
                }

                bool runtimeChange = newPort != port ||
                    !String.Equals(canonicalSource, sourceRoot, StringComparison.OrdinalIgnoreCase);
                if (runtimeChange && (ownedPortal || startupPending || stopping || operationBusy || indexBusy))
                {
                    error = "请先停止门户并等待索引完成，再修改端口或源目录。";
                    return false;
                }

                try
                {
                    SaveSettingsFile(canonicalSource, newPort, newAutoOpen, newAutoStart);
                }
                catch (Exception ex)
                {
                    error = "保存设置失败：" + ex.Message;
                    return false;
                }

                changed = newPort != port ||
                    !String.Equals(canonicalSource, sourceRoot, StringComparison.OrdinalIgnoreCase) ||
                    newAutoOpen != autoOpen || newAutoStart != autoStart;
                sourceRoot = canonicalSource;
                port = newPort;
                autoOpen = newAutoOpen;
                autoStart = newAutoStart;
                configurationGeneration++;
            }

            AppendLog("设置已保存。只读源目录：" + (String.IsNullOrWhiteSpace(canonicalSource) ? "未选择" : canonicalSource) + "；端口：" + newPort.ToString(CultureInfo.InvariantCulture), "信息");
            if (changed) RaiseChanged();
            return true;
        }

        public string ReadLogTail(int maxBytes)
        {
            if (maxBytes <= 0) return "";
            if (maxBytes > MaximumLogTailBytes) maxBytes = MaximumLogTailBytes;

            lock (logLock)
            {
                try
                {
                    if (!File.Exists(logPath)) return "暂无日志。";
                    using (FileStream stream = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        long start = Math.Max(0, stream.Length - maxBytes);
                        stream.Seek(start, SeekOrigin.Begin);
                        int length = (int)Math.Min(maxBytes, stream.Length - start);
                        byte[] buffer = new byte[length];
                        int read = 0;
                        while (read < length)
                        {
                            int count = stream.Read(buffer, read, length - read);
                            if (count <= 0) break;
                            read += count;
                        }

                        int offset = 0;
                        if (start > 0)
                        {
                            while (offset < read && (buffer[offset] & 0xC0) == 0x80) offset++;
                        }
                        string text = Encoding.UTF8.GetString(buffer, offset, read - offset);
                        if (start > 0)
                        {
                            int firstNewLine = text.IndexOf('\n');
                            if (firstNewLine >= 0) text = text.Substring(firstNewLine + 1);
                        }
                        return text;
                    }
                }
                catch
                {
                    return "日志暂不可读。";
                }
            }
        }

        public void ClearLog()
        {
            lock (logLock)
            {
                try
                {
                    Directory.CreateDirectory(dataDirectory);
                    File.WriteAllText(logPath, "", new UTF8Encoding(true));
                }
                catch
                {
                    return;
                }
            }
            RaiseLogChanged();
        }

        public void Shutdown()
        {
            Process trackedIndex;
            Process trackedPortal;
            IntPtr trackedIndexJob;
            IntPtr trackedPortalJob;
            int trackedPort;

            lock (stateLock)
            {
                if (disposed) return;
                disposed = true;
                closing = true;
                operationGeneration++;
                indexGeneration++;
                configurationGeneration++;
                startupPending = false;
                stopping = true;
                operationBusy = true;
                indexBusy = false;
            }

            try { AppDomain.CurrentDomain.ProcessExit -= OnProcessExit; } catch { }

            lock (launchLock)
            {
                lock (stateLock)
                {
                    trackedIndex = indexProcess;
                    trackedPortal = portalProcess;
                    trackedIndexJob = indexJob;
                    trackedPortalJob = portalJob;
                    trackedPort = activePort;
                    indexProcess = null;
                    portalProcess = null;
                    indexJob = IntPtr.Zero;
                    portalJob = IntPtr.Zero;
                }
            }

            if (trackedIndex != null || trackedIndexJob != IntPtr.Zero)
            {
                AppendLog("管理器正在关闭，停止未完成的索引进程树。", "信息");
                StopTrackedProcessTree(trackedIndex, trackedIndexJob, 2500, 2000);
            }
            CloseJobHandle(trackedIndexJob);

            if (trackedPortal != null || trackedPortalJob != IntPtr.Zero)
            {
                AppendLog("管理器正在关闭，停止门户进程树。", "信息");
                StopTrackedProcessTree(trackedPortal, trackedPortalJob, 3500, 2500);
                WaitForPortClosed(trackedPort, 2000);
            }
            CloseJobHandle(trackedPortalJob);

            if (trackedIndex != null) try { trackedIndex.Dispose(); } catch { }
            if (trackedPortal != null) try { trackedPortal.Dispose(); } catch { }

            lock (stateLock)
            {
                ownedPortal = false;
                stopping = false;
                operationBusy = false;
                indexBusy = false;
                portalStartedAt = DateTime.MinValue;
                startupDeadline = DateTime.MinValue;
                SetStateLocked(PortalState.Stopped, "门户服务已停止");
            }
        }

        public void Dispose()
        {
            Shutdown();
            GC.SuppressFinalize(this);
        }

        private void StartOperationCore(int generation)
        {
            string sourceSnapshot;
            int portSnapshot;
            bool openAfterStart;
            string canonicalSource;
            string node;
            string error;

            try
            {
                lock (stateLock)
                {
                    if (!IsOperationCurrentLocked(generation)) return;
                    sourceSnapshot = sourceRoot;
                    portSnapshot = port;
                    openAfterStart = autoOpen;
                }

                if (!ValidateProject(sourceSnapshot, out canonicalSource, out node, out error))
                {
                    FinishOperationError(generation, error);
                    return;
                }

                bool hasSource = !String.IsNullOrWhiteSpace(canonicalSource);
                lock (stateLock)
                {
                    if (!IsOperationCurrentLocked(generation)) return;
                    indexBusy = true;
                    indexGeneration++;
                    SetStateLocked(PortalState.Starting, hasSource ? "正在刷新只读索引…" : "正在准备未选择目录页面…");
                }
                RaiseChanged();
                AppendLog(hasSource ? "开始只读刷新文件索引：" + canonicalSource : "未选择目录，正在生成空索引页面。", "信息");

                IndexRunResult indexResult = RunIndexProcess(node, canonicalSource, generation, true, !hasSource);
                lock (stateLock)
                {
                    if (operationGeneration == generation) indexBusy = false;
                }
                RaiseChanged();

                if (!IsOperationCurrent(generation)) return;
                if (indexResult.ExitCode != 0)
                {
                    string detail = String.IsNullOrWhiteSpace(indexResult.Output) ? "未知错误" : indexResult.Output;
                    AppendLog("索引刷新失败：" + detail, "错误");
                    FinishOperationError(generation, "索引刷新失败，请查看日志");
                    return;
                }

                AppendLog(hasSource ? "文件索引刷新完成。" : "空索引页面已准备完成。", "信息");
                LoadSummaryAndNotify();

                if (!ValidateProject(canonicalSource, out canonicalSource, out node, out error))
                {
                    FinishOperationError(generation, error);
                    return;
                }

                if (IsPortalHealthy(portSnapshot))
                {
                    lock (stateLock)
                    {
                        if (!IsOperationCurrentLocked(generation)) return;
                        operationBusy = false;
                        startupPending = false;
                        ownedPortal = false;
                        portalStartedAt = DateTime.MinValue;
                        SetStateLocked(PortalState.External, "检测到管理器之外已运行的 FILE 门户");
                    }
                    AppendLog("当前端口已有 FILE 门户运行，未重复启动。", "警告");
                    RaiseChanged();
                    return;
                }
                if (IsPortOpen(portSnapshot))
                {
                    lock (stateLock)
                    {
                        if (!IsOperationCurrentLocked(generation)) return;
                        operationBusy = false;
                        startupPending = false;
                        ownedPortal = false;
                        portalStartedAt = DateTime.MinValue;
                        SetStateLocked(PortalState.Occupied, "端口 " + portSnapshot.ToString(CultureInfo.InvariantCulture) + " 被其他程序占用，请在设置中更换端口");
                    }
                    AppendLog("端口 " + portSnapshot.ToString(CultureInfo.InvariantCulture) + " 被其他程序占用，已取消启动。", "错误");
                    RaiseChanged();
                    return;
                }

                if (!LaunchPortal(node, canonicalSource, portSnapshot, generation, out error))
                {
                    FinishOperationError(generation, "启动失败：" + error);
                    return;
                }

                WaitForPortalReadiness(generation, openAfterStart);
            }
            catch (Exception ex)
            {
                AppendLog("启动失败：" + ex.Message, "错误");
                FinishOperationError(generation, "启动失败：" + ex.Message);
            }
            finally
            {
                lock (stateLock)
                {
                    if (operationGeneration == generation && !startupPending) indexBusy = false;
                }
            }
        }

        private void StopOperationCore(int generation, bool restart)
        {
            Process tracked;
            IntPtr trackedJob;
            int stoppingPort;
            bool exited;
            bool portReleased;

            lock (stateLock)
            {
                if (disposed || operationGeneration != generation) return;
                tracked = portalProcess;
                trackedJob = portalJob;
                stoppingPort = activePort;
            }

            exited = tracked == null || IsProcessExited(tracked);
            if (!exited)
            {
                if (trackedJob != IntPtr.Zero)
                {
                    try { TerminateJobObject(trackedJob, 0); } catch { }
                    exited = WaitForProcessExit(tracked, 8000);
                }
                if (!exited)
                {
                    int pid = GetProcessId(tracked);
                    if (pid > 0) SafeTaskKill(pid);
                    exited = WaitForProcessExit(tracked, 6000);
                }
                if (!exited)
                {
                    try { tracked.Kill(); } catch { }
                    exited = WaitForProcessExit(tracked, 3000);
                }
            }

            IntPtr jobToClose = IntPtr.Zero;
            lock (stateLock)
            {
                if (portalJob == trackedJob)
                {
                    portalJob = IntPtr.Zero;
                    jobToClose = trackedJob;
                }
            }
            CloseJobHandle(jobToClose);
            if (!exited) exited = WaitForProcessExit(tracked, 2500);
            portReleased = exited && WaitForPortClosed(stoppingPort, 5000);

            lock (stateLock)
            {
                if (disposed || operationGeneration != generation) return;
                stopping = false;
                startupPending = false;
                if (exited && Object.ReferenceEquals(portalProcess, tracked)) portalProcess = null;
                ownedPortal = !exited;
                if (exited)
                {
                    portalStartedAt = DateTime.MinValue;
                    startupDeadline = DateTime.MinValue;
                }

                if (!exited || !portReleased)
                {
                    operationBusy = false;
                    SetStateLocked(PortalState.Error, "服务未能完全停止，请查看运行日志");
                }
                else if (restart)
                {
                    operationBusy = true;
                    SetStateLocked(PortalState.Starting, "正在刷新只读索引…");
                }
                else
                {
                    operationBusy = false;
                    SetStateLocked(PortalState.Stopped, "门户服务已停止");
                }
            }

            if (tracked != null && exited) try { tracked.Dispose(); } catch { }

            if (!exited || !portReleased)
            {
                AppendLog("门户进程或端口未能完全释放；已取消后续启动。", "错误");
                RaiseChanged();
                return;
            }

            AppendLog(restart ? "门户服务已停止，准备重新启动。" : "门户服务已停止。", "信息");
            RaiseChanged();
            if (restart) StartOperationCore(generation);
        }

        private void RefreshIndexOperationCore(int generation, string sourceSnapshot)
        {
            try
            {
                string canonicalSource;
                string node;
                string error;
                if (!ValidateProject(sourceSnapshot, out canonicalSource, out node, out error))
                {
                    AppendLog("索引刷新失败：" + error, "错误");
                    return;
                }

                AppendLog("开始只读刷新文件索引：" + canonicalSource, "信息");
                IndexRunResult result = RunIndexProcess(node, canonicalSource, generation, false, false);
                if (!IsIndexCurrent(generation)) return;
                if (result.ExitCode == 0)
                {
                    AppendLog("文件索引刷新完成。", "信息");
                    LoadSummaryAndNotify();
                }
                else
                {
                    string detail = String.IsNullOrWhiteSpace(result.Output) ? "未知错误" : result.Output;
                    AppendLog("索引刷新失败：" + detail, "错误");
                }
            }
            catch (Exception ex)
            {
                AppendLog("索引刷新失败：" + ex.Message, "错误");
            }
            finally
            {
                lock (stateLock)
                {
                    if (!disposed && indexGeneration == generation) indexBusy = false;
                }
                RaiseChanged();
            }
        }

        private void SelectSourceOperationCore(int generation, string canonicalSource)
        {
            try
            {
                string verifiedSource;
                string node;
                string error;
                if (!ValidateProject(canonicalSource, out verifiedSource, out node, out error))
                    throw new InvalidOperationException(error);

                AppendLog("开始为新目录生成只读索引：" + verifiedSource, "信息");
                IndexRunResult result = RunIndexProcess(node, verifiedSource, generation, false, false);
                if (!IsIndexCurrent(generation)) return;
                if (result.ExitCode != 0)
                {
                    string detail = String.IsNullOrWhiteSpace(result.Output) ? "未知错误" : result.Output;
                    throw new InvalidOperationException("目录索引失败：" + detail);
                }

                lock (stateLock)
                {
                    if (!IsIndexCurrentLocked(generation)) return;
                    SaveSettingsFile(verifiedSource, port, autoOpen, autoStart);
                    sourceRoot = verifiedSource;
                    activeSourceRoot = verifiedSource;
                    configurationGeneration++;
                }
                AppendLog("索引目录已切换并同步到前端：" + verifiedSource, "信息");
                LoadSummaryAndNotify();
            }
            finally
            {
                lock (stateLock)
                {
                    if (!disposed && indexGeneration == generation) indexBusy = false;
                }
                RaiseChanged();
            }
        }

        private void ResetIndexOperationCore(int generation)
        {
            try
            {
                string ignoredSource;
                string node;
                string error;
                if (!ValidateProject("", out ignoredSource, out node, out error))
                    throw new InvalidOperationException(error);

                AppendLog("正在解除索引目录关联。源目录中的文件不会被修改。", "信息");
                IndexRunResult result = RunIndexProcess(node, "", generation, false, true);
                if (!IsIndexCurrent(generation)) return;
                if (result.ExitCode != 0)
                {
                    string detail = String.IsNullOrWhiteSpace(result.Output) ? "未知错误" : result.Output;
                    throw new InvalidOperationException("重置索引失败：" + detail);
                }

                lock (stateLock)
                {
                    if (!IsIndexCurrentLocked(generation)) return;
                    SaveSettingsFile("", port, autoOpen, autoStart);
                    sourceRoot = "";
                    activeSourceRoot = "";
                    summary = new IndexSummary();
                    configurationGeneration++;
                }
                LoadSummaryAndNotify();
                AppendLog("索引已重置，当前未选择任何目录。", "信息");
            }
            finally
            {
                lock (stateLock)
                {
                    if (!disposed && indexGeneration == generation) indexBusy = false;
                }
                RaiseChanged();
            }
        }

        private IndexRunResult RunIndexProcess(string node, string canonicalSource, int generation, bool belongsToStart, bool reset)
        {
            IndexRunResult result = new IndexRunResult();
            result.ExitCode = -1;
            result.Output = "";
            StringBuilder output = new StringBuilder();
            Process process = null;
            IntPtr job = IntPtr.Zero;
            bool registered = false;

            try
            {
                string jobError;
                if (!TryCreateKillOnCloseJob(out job, out jobError))
                {
                    result.Output = jobError;
                    return result;
                }

                lock (launchLock)
                {
                    lock (stateLock)
                    {
                        bool current = belongsToStart ? IsOperationCurrentLocked(generation) : IsIndexCurrentLocked(generation);
                        if (disposed || closing || !current)
                        {
                            result.Output = "管理器正在关闭或操作已取消。";
                            return result;
                        }
                    }

                    ProcessStartInfo info = new ProcessStartInfo();
                    info.FileName = node;
                    info.Arguments = Quote(Path.Combine(projectRoot, "scripts", "generate-file-index.mjs")) + (reset ? " --reset" : "");
                    info.WorkingDirectory = projectRoot;
                    info.UseShellExecute = false;
                    info.CreateNoWindow = true;
                    info.RedirectStandardOutput = true;
                    info.RedirectStandardError = true;
                    if (!String.IsNullOrWhiteSpace(canonicalSource)) info.EnvironmentVariables["FILE_PORTAL_ROOT"] = canonicalSource;

                    process = new Process();
                    process.StartInfo = info;
                    process.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    {
                        if (e.Data != null) AppendBounded(output, e.Data);
                    };
                    process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                    {
                        if (e.Data != null) AppendBounded(output, e.Data);
                    };

                    if (!process.Start())
                    {
                        result.Output = "索引进程未能启动。";
                        return result;
                    }
                    if (!AssignProcessToJobObject(job, process.Handle))
                    {
                        result.Output = "无法启用索引进程树保护，已取消索引。";
                        StopTrackedProcessTree(process, job, 1500, 1500);
                        return result;
                    }

                    lock (stateLock)
                    {
                        bool current = belongsToStart ? IsOperationCurrentLocked(generation) : IsIndexCurrentLocked(generation);
                        if (disposed || closing || !current)
                        {
                            result.Output = "管理器正在关闭或操作已取消。";
                            StopTrackedProcessTree(process, job, 1500, 1500);
                            return result;
                        }
                        indexProcess = process;
                        indexJob = job;
                        registered = true;
                    }
                }

                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                if (!process.WaitForExit(IndexTimeoutMilliseconds))
                {
                    result.Output = "索引操作超时。";
                    StopTrackedProcessTree(process, job, 2000, 2000);
                    return result;
                }
                process.WaitForExit();
                lock (output) result.Output = output.ToString().Trim();
                result.ExitCode = process.ExitCode;
                return result;
            }
            catch (Exception ex)
            {
                result.Output = ex.Message;
                if (process != null && !IsProcessExited(process)) StopTrackedProcessTree(process, job, 1500, 1500);
                return result;
            }
            finally
            {
                IntPtr jobToClose = IntPtr.Zero;
                lock (stateLock)
                {
                    if (registered && Object.ReferenceEquals(indexProcess, process)) indexProcess = null;
                    if (registered && indexJob == job)
                    {
                        indexJob = IntPtr.Zero;
                        jobToClose = job;
                    }
                    else if (!registered)
                    {
                        jobToClose = job;
                    }
                }
                CloseJobHandle(jobToClose);
                if (process != null) try { process.Dispose(); } catch { }
            }
        }

        private bool LaunchPortal(string node, string canonicalSource, int launchPort, int generation, out string error)
        {
            error = "";
            Process process = null;
            IntPtr job = IntPtr.Zero;
            bool registered = false;

            try
            {
                string jobError;
                if (!TryCreateKillOnCloseJob(out job, out jobError))
                {
                    error = jobError;
                    return false;
                }

                lock (launchLock)
                {
                    lock (stateLock)
                    {
                        if (!IsOperationCurrentLocked(generation))
                        {
                            error = "启动操作已取消。";
                            return false;
                        }
                    }

                    string nextCli = Path.Combine(projectRoot, "node_modules", "next", "dist", "bin", "next");
                    ProcessStartInfo info = new ProcessStartInfo();
                    info.FileName = node;
                    info.Arguments = Quote(nextCli) + " dev -H 127.0.0.1 -p " + launchPort.ToString(CultureInfo.InvariantCulture);
                    info.WorkingDirectory = projectRoot;
                    info.UseShellExecute = false;
                    info.CreateNoWindow = true;
                    info.RedirectStandardOutput = true;
                    info.RedirectStandardError = true;
                    if (!String.IsNullOrWhiteSpace(canonicalSource))
                        info.EnvironmentVariables["FILE_PORTAL_ROOT"] = canonicalSource;
                    else
                        info.EnvironmentVariables["FILE_PORTAL_DISABLED"] = "1";
                    info.EnvironmentVariables["NEXT_TELEMETRY_DISABLED"] = "1";

                    process = new Process();
                    process.StartInfo = info;
                    process.EnableRaisingEvents = true;
                    process.OutputDataReceived += OnPortalOutput;
                    process.ErrorDataReceived += OnPortalOutput;
                    process.Exited += OnPortalExited;

                    if (!process.Start())
                    {
                        error = "门户进程未能启动。";
                        return false;
                    }
                    if (!AssignProcessToJobObject(job, process.Handle))
                    {
                        error = "无法启用门户进程树保护，已取消启动。";
                        StopTrackedProcessTree(process, job, 2000, 1500);
                        return false;
                    }

                    lock (stateLock)
                    {
                        if (!IsOperationCurrentLocked(generation))
                        {
                            error = "启动操作已取消。";
                            StopTrackedProcessTree(process, job, 2000, 1500);
                            return false;
                        }
                        portalProcess = process;
                        portalJob = job;
                        activeSourceRoot = canonicalSource;
                        activePort = launchPort;
                        portalStartedAt = DateTime.Now;
                        startupDeadline = DateTime.Now.AddSeconds(StartupTimeoutSeconds);
                        startupPending = true;
                        stopping = false;
                        ownedPortal = true;
                        SetStateLocked(PortalState.Starting, "正在启动门户服务…");
                        registered = true;
                    }
                }

                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                AppendLog("门户服务进程已启动，等待健康检查：http://127.0.0.1:" + launchPort.ToString(CultureInfo.InvariantCulture), "信息");
                RaiseChanged();
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                if (registered)
                {
                    bool detached = false;
                    IntPtr jobToClose = IntPtr.Zero;
                    lock (stateLock)
                    {
                        if (Object.ReferenceEquals(portalProcess, process))
                        {
                            portalProcess = null;
                            if (portalJob == job)
                            {
                                portalJob = IntPtr.Zero;
                                jobToClose = job;
                            }
                            ownedPortal = false;
                            startupPending = false;
                            portalStartedAt = DateTime.MinValue;
                            startupDeadline = DateTime.MinValue;
                            detached = true;
                        }
                    }
                    if (detached)
                    {
                        StopTrackedProcessTree(process, jobToClose, 2000, 1500);
                        CloseJobHandle(jobToClose);
                        try { process.Dispose(); } catch { }
                    }
                }
                return false;
            }
            finally
            {
                if (!registered)
                {
                    if (process != null && !IsProcessExited(process)) StopTrackedProcessTree(process, job, 1500, 1500);
                    CloseJobHandle(job);
                    if (process != null) try { process.Dispose(); } catch { }
                }
            }
        }

        private void WaitForPortalReadiness(int generation, bool openAfterStart)
        {
            while (true)
            {
                Process tracked;
                int checkedPort;
                DateTime deadline;
                lock (stateLock)
                {
                    if (!IsOperationCurrentLocked(generation) || !startupPending || stopping) return;
                    tracked = portalProcess;
                    checkedPort = activePort;
                    deadline = startupDeadline;
                }

                if (tracked == null || IsProcessExited(tracked))
                {
                    HandlePortalExit(tracked);
                    return;
                }

                if (IsPortalHealthy(checkedPort))
                {
                    string readyUrl;
                    lock (stateLock)
                    {
                        if (!IsOperationCurrentLocked(generation) || !startupPending || stopping) return;
                        startupPending = false;
                        operationBusy = false;
                        SetStateLocked(PortalState.Running, "门户服务运行中");
                        readyUrl = "http://127.0.0.1:" + activePort.ToString(CultureInfo.InvariantCulture);
                    }
                    AppendLog("门户服务已就绪：" + readyUrl, "信息");
                    RaiseChanged();
                    if (openAfterStart) OpenBrowser(readyUrl);
                    return;
                }

                if (DateTime.Now > deadline)
                {
                    lock (stateLock)
                    {
                        if (!IsOperationCurrentLocked(generation) || !startupPending || stopping) return;
                        startupPending = false;
                        operationBusy = false;
                        SetStateLocked(PortalState.Error, "启动超时，请查看运行日志");
                    }
                    AppendLog("门户健康检查超时；进程仍由管理器持有，可稍后重试健康检查或停止。", "错误");
                    RaiseChanged();
                    return;
                }
                Thread.Sleep(450);
            }
        }

        private void CheckHealthCore(int checkedPort, int operationSnapshot, int configurationSnapshot)
        {
            bool healthy = IsPortalHealthy(checkedPort);
            bool portOpen = healthy || IsPortOpen(checkedPort);
            bool changed = false;

            lock (stateLock)
            {
                if (disposed || closing || stopping) return;
                int currentHealthPort = (ownedPortal || startupPending || stopping) ? activePort : port;
                if (checkedPort != currentHealthPort || configurationSnapshot != configurationGeneration) return;
                if (operationSnapshot != operationGeneration) return;
                if (operationBusy || indexBusy) return;

                if (ownedPortal)
                {
                    if (healthy && state != PortalState.Running)
                    {
                        SetStateLocked(PortalState.Running, "门户服务运行中");
                        changed = true;
                    }
                }
                else if (healthy)
                {
                    if (state != PortalState.External)
                    {
                        portalStartedAt = DateTime.MinValue;
                        SetStateLocked(PortalState.External, "检测到外部运行的门户");
                        changed = true;
                    }
                }
                else if (portOpen)
                {
                    if (state != PortalState.Occupied)
                    {
                        portalStartedAt = DateTime.MinValue;
                        SetStateLocked(PortalState.Occupied, "端口 " + checkedPort.ToString(CultureInfo.InvariantCulture) + " 被其他程序占用，请在设置中更换端口");
                        changed = true;
                    }
                }
                else if (state != PortalState.Stopped)
                {
                    portalStartedAt = DateTime.MinValue;
                    SetStateLocked(PortalState.Stopped, "门户服务已停止");
                    changed = true;
                }
            }

            if (changed) RaiseChanged();
        }

        private void OnPortalOutput(object sender, DataReceivedEventArgs e)
        {
            if (String.IsNullOrWhiteSpace(e.Data)) return;
            lock (stateLock)
            {
                if (closing || disposed || !Object.ReferenceEquals(portalProcess, sender)) return;
            }
            string clean = Regex.Replace(e.Data, "\\x1B\\[[0-?]*[ -/]*[@-~]", "");
            AppendLog(clean, "服务");
        }

        private void OnPortalExited(object sender, EventArgs e)
        {
            Process process = sender as Process;
            if (process == null) return;
            HandlePortalExit(process);
        }

        private void HandlePortalExit(Process process)
        {
            IntPtr jobToClose = IntPtr.Zero;
            int exitCode = -1;
            bool shouldNotify = false;

            lock (stateLock)
            {
                if (disposed || closing || stopping) return;
                if (process == null || !Object.ReferenceEquals(portalProcess, process)) return;
                try { exitCode = process.ExitCode; } catch { }
                portalProcess = null;
                jobToClose = portalJob;
                portalJob = IntPtr.Zero;
                ownedPortal = false;
                startupPending = false;
                operationBusy = false;
                portalStartedAt = DateTime.MinValue;
                startupDeadline = DateTime.MinValue;
                operationGeneration++;
                SetStateLocked(exitCode == 0 ? PortalState.Stopped : PortalState.Error,
                    exitCode == 0 ? "门户服务已停止" : "门户进程意外退出");
                shouldNotify = true;
            }

            CloseJobHandle(jobToClose);
            try { process.Dispose(); } catch { }
            if (shouldNotify)
            {
                AppendLog("门户服务进程已退出，代码 " + exitCode.ToString(CultureInfo.InvariantCulture), exitCode == 0 ? "信息" : "错误");
                RaiseChanged();
            }
        }

        private void FinishOperationError(int generation, string message)
        {
            bool changed = false;
            lock (stateLock)
            {
                if (!IsOperationCurrentLocked(generation)) return;
                operationBusy = false;
                indexBusy = false;
                startupPending = false;
                stopping = false;
                if (!ownedPortal) portalStartedAt = DateTime.MinValue;
                SetStateLocked(PortalState.Error, message);
                changed = true;
            }
            AppendLog(message, "错误");
            if (changed) RaiseChanged();
        }

        private bool ValidateProject(string proposedSource, out string canonicalSource, out string node, out string error)
        {
            canonicalSource = "";
            node = "";
            error = "";
            if (!String.IsNullOrWhiteSpace(proposedSource) &&
                !TryValidateSource(proposedSource, out canonicalSource, out error)) return false;
            if (!File.Exists(Path.Combine(projectRoot, "package.json")))
            {
                error = "管理器必须与门户项目放在同一目录。";
                return false;
            }
            if (!File.Exists(Path.Combine(projectRoot, "scripts", "generate-file-index.mjs")))
            {
                error = "缺少索引生成脚本。";
                return false;
            }
            if (!File.Exists(Path.Combine(projectRoot, "node_modules", "next", "dist", "bin", "next")))
            {
                error = "缺少门户依赖，请先安装项目依赖。";
                return false;
            }

            lock (stateLock) node = nodeExecutable;
            if (String.IsNullOrEmpty(node) || !File.Exists(node) || !IsNodeVersionCompatible(node))
            {
                node = ResolveNodeExecutable();
                lock (stateLock)
                {
                    nodeExecutable = node;
                    nodeDisplay = BuildNodeDisplay(node);
                }
            }
            if (String.IsNullOrEmpty(node))
            {
                error = "未找到兼容的 Node.js 22.13 或更高版本。";
                return false;
            }
            return true;
        }

        private bool TryValidateSource(string proposedSource, out string canonicalSource, out string error)
        {
            canonicalSource = "";
            error = "";
            string candidate;
            if (!TryResolveFinalDirectory(proposedSource, out candidate, out error))
            {
                error = "只读源目录不可用：" + error;
                return false;
            }

            if (IsPathInsideOrSame(candidate, projectRoot) || IsPathInsideOrSame(projectRoot, candidate))
            {
                error = "只读源目录不能与门户项目目录重叠。";
                return false;
            }
            canonicalSource = candidate;
            return true;
        }

        private void LoadSummaryAndNotify()
        {
            IndexSummary loaded;
            string error;
            if (TryReadIndexSummary(out loaded, out error))
            {
                lock (stateLock)
                {
                    if (!disposed) summary = loaded;
                }
                RaiseChanged();
            }
            else
            {
                AppendLog("读取索引摘要失败：" + error, "警告");
            }
        }

        private bool TryReadIndexSummary(out IndexSummary result, out string error)
        {
            result = null;
            error = "";
            string indexPath = Path.Combine(projectRoot, "public", "file-index.json");
            try
            {
                using (FileStream stream = new FileStream(indexPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    int length = (int)Math.Min(262144, stream.Length);
                    byte[] buffer = new byte[length];
                    int read = 0;
                    while (read < length)
                    {
                        int count = stream.Read(buffer, read, length - read);
                        if (count <= 0) break;
                        read += count;
                    }
                    string text = Encoding.UTF8.GetString(buffer, 0, read);
                    if (text.IndexOf("\"summary\"", StringComparison.Ordinal) < 0)
                    {
                        error = "索引摘要字段不存在。";
                        return false;
                    }

                    long files = MatchLong(text, "\\\"files\\\"\\s*:\\s*(\\d+)");
                    long folders = MatchLong(text, "\\\"folders\\\"\\s*:\\s*(\\d+)");
                    long bytes = MatchLong(text, "\\\"bytes\\\"\\s*:\\s*([0-9.]+)");
                    long coreFiles = MatchLong(text, "\\\"coreFiles\\\"\\s*:\\s*(\\d+)");
                    long errors = MatchLong(text, "\\\"errors\\\"\\s*:\\s*(\\d+)");
                    DateTime generatedAt = DateTime.MinValue;
                    Match dateMatch = Regex.Match(text, "\\\"generatedAt\\\"\\s*:\\s*\\\"([^\\\"]+)\\\"");
                    DateTime parsed;
                    if (dateMatch.Success && DateTime.TryParse(dateMatch.Groups[1].Value, CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind, out parsed))
                    {
                        generatedAt = parsed.ToLocalTime();
                    }
                    result = new IndexSummary(files, folders, bytes, coreFiles, errors, generatedAt);
                    return true;
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static long MatchLong(string text, string pattern)
        {
            Match match = Regex.Match(text, pattern);
            double value;
            if (match.Success && Double.TryParse(match.Groups[1].Value, NumberStyles.Any,
                CultureInfo.InvariantCulture, out value)) return (long)value;
            return 0;
        }

        private string ResolveNodeExecutable()
        {
            List<string> candidates = new List<string>();
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            candidates.Add(Path.Combine(profile, ".cache", "codex-runtimes", "codex-primary-runtime", "dependencies", "node", "bin", "node.exe"));
            candidates.Add(Path.Combine(projectRoot, "runtime", "node.exe"));
            candidates.Add(@"E:\PATH\nodejs\node.exe");
            string pathValue = Environment.GetEnvironmentVariable("PATH") ?? "";
            string[] paths = pathValue.Split(Path.PathSeparator);
            foreach (string folder in paths)
            {
                if (!String.IsNullOrWhiteSpace(folder)) candidates.Add(Path.Combine(folder.Trim(), "node.exe"));
            }

            HashSet<string> visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string candidate in candidates)
            {
                try
                {
                    string full = Path.GetFullPath(candidate);
                    if (!visited.Add(full)) continue;
                    if (File.Exists(full) && IsNodeVersionCompatible(full)) return full;
                }
                catch { }
            }
            return "";
        }

        private static bool IsNodeVersionCompatible(string node)
        {
            string version = ReadNodeVersion(node).Trim().TrimStart('v');
            if (version.Length == 0) return false;
            string[] parts = version.Split('.');
            int major;
            int minor = 0;
            if (parts.Length == 0 || !Int32.TryParse(parts[0], out major)) return false;
            if (parts.Length > 1) Int32.TryParse(parts[1], out minor);
            return major > 22 || (major == 22 && minor >= 13);
        }

        private static string ReadNodeVersion(string node)
        {
            try
            {
                ProcessStartInfo info = new ProcessStartInfo(node, "--version");
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                info.RedirectStandardOutput = true;
                info.RedirectStandardError = true;
                using (Process process = new Process())
                {
                    process.StartInfo = info;
                    if (!process.Start()) return "";
                    if (!process.WaitForExit(3000))
                    {
                        try { process.Kill(); } catch { }
                        try { process.WaitForExit(1000); } catch { }
                        return "";
                    }
                    return process.StandardOutput.ReadToEnd().Trim();
                }
            }
            catch
            {
                return "";
            }
        }

        private static string BuildNodeDisplay(string node)
        {
            if (String.IsNullOrEmpty(node)) return "未找到兼容版本";
            string version = ReadNodeVersion(node);
            if (String.IsNullOrEmpty(version)) return "版本读取失败";
            return version + " · " + ShortenPath(node, 54);
        }

        private static string FindProjectRoot(string startPath)
        {
            string current;
            try { current = Path.GetFullPath(startPath); }
            catch { return startPath; }

            for (int depth = 0; depth < 6 && !String.IsNullOrEmpty(current); depth++)
            {
                if (File.Exists(Path.Combine(current, "package.json")) &&
                    Directory.Exists(Path.Combine(current, "scripts"))) return current;
                DirectoryInfo parent = Directory.GetParent(current);
                if (parent == null) break;
                current = parent.FullName;
            }
            return Path.GetFullPath(startPath);
        }

        private static bool TryResolveFinalDirectory(string path, out string finalPath, out string error)
        {
            finalPath = "";
            error = "";
            if (String.IsNullOrWhiteSpace(path))
            {
                error = "目录路径为空。";
                return false;
            }

            string fullPath;
            try { fullPath = Path.GetFullPath(path.Trim()); }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
            if (!Directory.Exists(fullPath))
            {
                error = "找不到目录：" + fullPath;
                return false;
            }

            try
            {
                using (SafeFileHandle handle = CreateFile(fullPath, 0,
                    FileShareRead | FileShareWrite | FileShareDelete, IntPtr.Zero,
                    OpenExisting, FileFlagBackupSemantics, IntPtr.Zero))
                {
                    if (handle == null || handle.IsInvalid)
                    {
                        error = new Win32Exception(Marshal.GetLastWin32Error()).Message;
                        return false;
                    }

                    StringBuilder buffer = new StringBuilder(512);
                    uint required = GetFinalPathNameByHandle(handle, buffer, (uint)buffer.Capacity, 0);
                    if (required == 0)
                    {
                        error = new Win32Exception(Marshal.GetLastWin32Error()).Message;
                        return false;
                    }
                    if (required >= buffer.Capacity)
                    {
                        buffer = new StringBuilder((int)required + 1);
                        required = GetFinalPathNameByHandle(handle, buffer, (uint)buffer.Capacity, 0);
                        if (required == 0 || required >= buffer.Capacity)
                        {
                            error = "无法解析目录的最终路径。";
                            return false;
                        }
                    }
                    finalPath = NormalizeFinalPath(buffer.ToString());
                    return true;
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static string NormalizeFinalPath(string path)
        {
            const string uncPrefix = @"\\?\UNC\";
            const string devicePrefix = @"\\?\";
            if (path.StartsWith(uncPrefix, StringComparison.OrdinalIgnoreCase))
            {
                path = @"\\" + path.Substring(uncPrefix.Length);
            }
            else if (path.StartsWith(devicePrefix, StringComparison.OrdinalIgnoreCase))
            {
                path = path.Substring(devicePrefix.Length);
            }
            string root = Path.GetPathRoot(path) ?? "";
            while (path.Length > root.Length &&
                (path[path.Length - 1] == Path.DirectorySeparatorChar ||
                 path[path.Length - 1] == Path.AltDirectorySeparatorChar))
            {
                path = path.Substring(0, path.Length - 1);
            }
            return path;
        }

        private static bool IsPathInsideOrSame(string candidate, string container)
        {
            string candidatePath = NormalizeFinalPath(candidate);
            string containerPath = NormalizeFinalPath(container);
            if (String.Equals(candidatePath, containerPath, StringComparison.OrdinalIgnoreCase)) return true;
            string prefix = containerPath.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal) ||
                containerPath.EndsWith(Path.AltDirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                ? containerPath : containerPath + Path.DirectorySeparatorChar;
            return candidatePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }

        private void LoadSettings()
        {
            if (!File.Exists(settingsPath))
            {
                string defaultCanonical;
                string defaultError;
                if (TryValidateSource(sourceRoot, out defaultCanonical, out defaultError)) sourceRoot = defaultCanonical;
                return;
            }

            string loadedSource = sourceRoot;
            int loadedPort = port;
            bool loadedAutoOpen = autoOpen;
            bool loadedAutoStart = autoStart;
            try
            {
                string[] lines = File.ReadAllLines(settingsPath, Encoding.UTF8);
                foreach (string raw in lines)
                {
                    int separator = raw.IndexOf('=');
                    if (separator <= 0) continue;
                    string key = raw.Substring(0, separator).Trim();
                    string value = raw.Substring(separator + 1).Trim();
                    if (key == "Source") loadedSource = value;
                    else if (key == "Port")
                    {
                        int parsed;
                        if (Int32.TryParse(value, out parsed) && parsed >= 1024 && parsed <= 65535) loadedPort = parsed;
                    }
                    else if (key == "AutoOpen") loadedAutoOpen = value.Equals("true", StringComparison.OrdinalIgnoreCase);
                    else if (key == "AutoStart") loadedAutoStart = value.Equals("true", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch
            {
                return;
            }

            string canonical;
            string validationError;
            if (String.IsNullOrWhiteSpace(loadedSource)) sourceRoot = "";
            else if (TryValidateSource(loadedSource, out canonical, out validationError)) sourceRoot = canonical;
            else
            {
                string fallback;
                if (TryValidateSource(sourceRoot, out fallback, out validationError)) sourceRoot = fallback;
            }
            port = loadedPort;
            autoOpen = loadedAutoOpen;
            autoStart = loadedAutoStart;
        }

        private void SaveSettingsFile(string savedSource, int savedPort, bool savedAutoOpen, bool savedAutoStart)
        {
            Directory.CreateDirectory(dataDirectory);
            string content = "Source=" + savedSource + Environment.NewLine +
                             "Port=" + savedPort.ToString(CultureInfo.InvariantCulture) + Environment.NewLine +
                             "AutoOpen=" + savedAutoOpen.ToString().ToLowerInvariant() + Environment.NewLine +
                             "AutoStart=" + savedAutoStart.ToString().ToLowerInvariant() + Environment.NewLine;
            string temporaryPath = Path.Combine(dataDirectory, "settings." + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllText(temporaryPath, content, new UTF8Encoding(true));
                if (File.Exists(settingsPath)) File.Replace(temporaryPath, settingsPath, null, true);
                else File.Move(temporaryPath, settingsPath);
            }
            finally
            {
                try { if (File.Exists(temporaryPath)) File.Delete(temporaryPath); } catch { }
            }
        }

        private static bool TryCreateKillOnCloseJob(out IntPtr job, out string error)
        {
            job = IntPtr.Zero;
            error = "";
            IntPtr created = CreateJobObject(IntPtr.Zero, null);
            if (created == IntPtr.Zero)
            {
                error = "无法创建安全的进程容器：" + new Win32Exception(Marshal.GetLastWin32Error()).Message;
                return false;
            }

            JobExtendedLimitInformation information = new JobExtendedLimitInformation();
            information.BasicLimitInformation.LimitFlags = JobObjectLimitKillOnJobClose;
            int length = Marshal.SizeOf(typeof(JobExtendedLimitInformation));
            IntPtr pointer = Marshal.AllocHGlobal(length);
            try
            {
                Marshal.StructureToPtr(information, pointer, false);
                if (!SetInformationJobObject(created, JobObjectExtendedLimitInformation, pointer, (uint)length))
                {
                    error = "无法配置安全的进程容器：" + new Win32Exception(Marshal.GetLastWin32Error()).Message;
                    CloseHandle(created);
                    return false;
                }
                job = created;
                return true;
            }
            catch (Exception ex)
            {
                CloseHandle(created);
                error = "无法配置安全的进程容器：" + ex.Message;
                return false;
            }
            finally
            {
                Marshal.FreeHGlobal(pointer);
            }
        }

        private static void StopTrackedProcessTree(Process process, IntPtr job, int jobWaitMilliseconds, int taskKillWaitMilliseconds)
        {
            bool exited = process == null || IsProcessExited(process);
            if (!exited && job != IntPtr.Zero)
            {
                try { TerminateJobObject(job, 1); } catch { }
                exited = WaitForProcessExit(process, jobWaitMilliseconds);
            }
            if (!exited && process != null)
            {
                int pid = GetProcessId(process);
                if (pid > 0) SafeTaskKill(pid);
                exited = WaitForProcessExit(process, taskKillWaitMilliseconds);
            }
            if (!exited && process != null)
            {
                try { process.Kill(); } catch { }
                WaitForProcessExit(process, 1500);
            }
        }

        private static bool SafeTaskKill(int pid)
        {
            if (pid <= 0) return false;
            try
            {
                ProcessStartInfo info = new ProcessStartInfo("taskkill.exe", "/PID " + pid.ToString(CultureInfo.InvariantCulture) + " /T /F");
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                using (Process process = Process.Start(info))
                {
                    if (process == null) return false;
                    if (!process.WaitForExit(6000))
                    {
                        try { process.Kill(); } catch { }
                        return false;
                    }
                    return process.ExitCode == 0;
                }
            }
            catch
            {
                return false;
            }
        }

        private static bool IsProcessExited(Process process)
        {
            if (process == null) return true;
            try { return process.HasExited; }
            catch { return false; }
        }

        private static bool WaitForProcessExit(Process process, int timeoutMilliseconds)
        {
            if (process == null) return true;
            try
            {
                if (process.HasExited) return true;
                return process.WaitForExit(timeoutMilliseconds) && process.HasExited;
            }
            catch
            {
                return false;
            }
        }

        private static int GetProcessId(Process process)
        {
            if (process == null) return -1;
            try { return process.Id; }
            catch { return -1; }
        }

        private static void CloseJobHandle(IntPtr job)
        {
            if (job == IntPtr.Zero) return;
            try { CloseHandle(job); } catch { }
        }

        private static bool WaitForPortClosed(int checkedPort, int timeoutMilliseconds)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMilliseconds);
            while (DateTime.UtcNow < deadline)
            {
                if (!IsPortOpen(checkedPort)) return true;
                Thread.Sleep(120);
            }
            return !IsPortOpen(checkedPort);
        }

        private static bool IsPortalHealthy(int checkedPort)
        {
            try
            {
                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(
                    "http://127.0.0.1:" + checkedPort.ToString(CultureInfo.InvariantCulture) + "/api/health");
                request.Method = "GET";
                request.Timeout = 850;
                request.ReadWriteTimeout = 850;
                request.Proxy = null;
                using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                using (StreamReader reader = new StreamReader(response.GetResponseStream()))
                {
                    string body = reader.ReadToEnd();
                    int code = (int)response.StatusCode;
                    return code >= 200 && code < 400 &&
                        body.IndexOf("file-portal", StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            catch
            {
                return false;
            }
        }

        private static bool IsPortOpen(int checkedPort)
        {
            TcpClient client = new TcpClient();
            try
            {
                IAsyncResult result = client.BeginConnect(IPAddress.Loopback, checkedPort, null, null);
                using (WaitHandle wait = result.AsyncWaitHandle)
                {
                    if (!wait.WaitOne(300)) return false;
                    client.EndConnect(result);
                    return true;
                }
            }
            catch
            {
                return false;
            }
            finally
            {
                client.Close();
            }
        }

        private static void AppendBounded(StringBuilder builder, string line)
        {
            lock (builder)
            {
                if (builder.Length >= 131072) return;
                int remaining = 131072 - builder.Length;
                if (line.Length > remaining) line = line.Substring(0, remaining);
                builder.AppendLine(line);
            }
        }

        private void AppendLog(string message, string level)
        {
            if (String.IsNullOrWhiteSpace(message)) return;
            string clean = message.Replace("\r", " ").Trim();
            string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) +
                "  " + level.PadRight(4) + "  " + clean;
            bool written = false;
            lock (logLock)
            {
                try
                {
                    Directory.CreateDirectory(dataDirectory);
                    RotateLogIfNeeded();
                    File.AppendAllText(logPath, line + Environment.NewLine, new UTF8Encoding(true));
                    written = true;
                }
                catch { }
            }
            if (written) RaiseLogChanged();
        }

        private void RotateLogIfNeeded()
        {
            if (!File.Exists(logPath)) return;
            FileInfo info = new FileInfo(logPath);
            if (info.Length < 3 * 1024 * 1024) return;
            string backup = logPath + ".1";
            try
            {
                if (File.Exists(backup)) File.Delete(backup);
                File.Move(logPath, backup);
            }
            catch { }
        }

        private void OpenBrowser(string url)
        {
            try
            {
                ProcessStartInfo info = new ProcessStartInfo(url);
                info.UseShellExecute = true;
                Process.Start(info);
                AppendLog("已在默认浏览器中打开门户。", "信息");
            }
            catch (Exception ex)
            {
                AppendLog("无法打开浏览器：" + ex.Message, "警告");
            }
        }

        private bool IsOperationCurrent(int generation)
        {
            lock (stateLock) return IsOperationCurrentLocked(generation);
        }

        private bool IsOperationCurrentLocked(int generation)
        {
            return !disposed && !closing && operationGeneration == generation;
        }

        private bool IsIndexCurrent(int generation)
        {
            lock (stateLock) return IsIndexCurrentLocked(generation);
        }

        private bool IsIndexCurrentLocked(int generation)
        {
            return !disposed && !closing && indexGeneration == generation;
        }

        private void SetStateLocked(PortalState newState, string description)
        {
            state = newState;
            stateDescription = description ?? "";
        }

        private void RaiseChanged()
        {
            lock (stateLock)
            {
                if (disposed || closing) return;
            }
            RaiseEventSafely(Changed);
        }

        private void RaiseLogChanged()
        {
            lock (stateLock)
            {
                if (disposed || closing) return;
            }
            RaiseEventSafely(LogChanged);
        }

        private void RaiseEventSafely(EventHandler handler)
        {
            if (handler == null) return;
            Delegate[] listeners = handler.GetInvocationList();
            foreach (Delegate listener in listeners)
            {
                try { ((EventHandler)listener)(this, EventArgs.Empty); }
                catch { }
            }
        }

        private static Task RunBackground(Action action)
        {
            return Task.Factory.StartNew(action, CancellationToken.None,
                TaskCreationOptions.None, TaskScheduler.Default);
        }

        private static Task CreateFaultedTask(string message)
        {
            TaskCompletionSource<int> completion = new TaskCompletionSource<int>();
            completion.SetException(new InvalidOperationException(message));
            return completion.Task;
        }

        private void OnProcessExit(object sender, EventArgs e)
        {
            Shutdown();
        }

        private static string Quote(string value)
        {
            return "\"" + value.Replace("\"", "\\\"") + "\"";
        }

        private static string ShortenPath(string path, int maximumLength)
        {
            if (String.IsNullOrEmpty(path) || path.Length <= maximumLength) return path;
            int left = Math.Max(4, (maximumLength - 3) / 2);
            int right = Math.Max(4, maximumLength - 3 - left);
            return path.Substring(0, left) + "…" + path.Substring(path.Length - right);
        }
    }
}
