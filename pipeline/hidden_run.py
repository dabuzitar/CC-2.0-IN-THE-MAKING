"""Run a program where nobody can see or hear it.

The program is started on its own invisible Windows desktop, so its windows can
never show up on the real screen, take the focus or change the screen mode.
Everything it starts is closed when this script ends.

    python pipeline/hidden_run.py [--timeout 60] [--log out.txt] -- program.exe args...

With --as-player the game behaves as on a player's first start (full screen, saved settings, restart
with another renderer), but still on the invisible desktop, with an empty profile and muted.
"""

import ctypes
import ctypes.wintypes as w
import os
import subprocess
import sys
import tempfile
import time

k32 = ctypes.WinDLL("kernel32", use_last_error=True)
u32 = ctypes.WinDLL("user32", use_last_error=True)

DESKTOP = "MeridianHiddenTests"
GENERIC_ALL = 0x10000000
CREATE_NO_WINDOW, BELOW_NORMAL, SUSPENDED = 0x08000000, 0x00004000, 0x00000004
UNICODE_ENV, STARTF_USESTDHANDLES = 0x00000400, 0x00000100


class STARTUPINFO(ctypes.Structure):
    _fields_ = (
        [("cb", w.DWORD), ("lpReserved", w.LPWSTR), ("lpDesktop", w.LPWSTR), ("lpTitle", w.LPWSTR)]
        + [(n, w.DWORD) for n in ("dwX", "dwY", "dwXSize", "dwYSize", "dwXCountChars", "dwYCountChars", "dwFillAttribute", "dwFlags")]
        + [
            ("wShowWindow", w.WORD),
            ("cbReserved2", w.WORD),
            ("lpReserved2", ctypes.c_void_p),
            ("hStdInput", w.HANDLE),
            ("hStdOutput", w.HANDLE),
            ("hStdError", w.HANDLE),
        ]
    )


class PROCESS_INFORMATION(ctypes.Structure):
    _fields_ = [("hProcess", w.HANDLE), ("hThread", w.HANDLE), ("dwProcessId", w.DWORD), ("dwThreadId", w.DWORD)]


class JOB_LIMITS(ctypes.Structure):
    _fields_ = [
        ("a", ctypes.c_int64),
        ("b", ctypes.c_int64),
        ("LimitFlags", w.DWORD),
        ("c", ctypes.c_size_t),
        ("d", ctypes.c_size_t),
        ("e", w.DWORD),
        ("f", ctypes.c_size_t),
        ("g", w.DWORD),
        ("h", w.DWORD),
        ("io", ctypes.c_uint64 * 6),
        ("i", ctypes.c_size_t),
        ("j", ctypes.c_size_t),
        ("k", ctypes.c_size_t),
        ("l", ctypes.c_size_t),
    ]


ENUM = ctypes.WINFUNCTYPE(w.BOOL, w.HWND, w.LPARAM)
u32.CreateDesktopW.restype = w.HANDLE
u32.CreateDesktopW.argtypes = [w.LPCWSTR, w.LPCWSTR, ctypes.c_void_p, w.DWORD, w.DWORD, ctypes.c_void_p]
u32.GetForegroundWindow.restype = w.HWND
u32.EnumDesktopWindows.argtypes = [w.HANDLE, ENUM, w.LPARAM]
k32.CreateJobObjectW.restype = w.HANDLE
k32.SetInformationJobObject.argtypes = [w.HANDLE, ctypes.c_int, ctypes.c_void_p, w.DWORD]
k32.QueryInformationJobObject.argtypes = [w.HANDLE, ctypes.c_int, ctypes.c_void_p, w.DWORD, ctypes.c_void_p]
k32.AssignProcessToJobObject.argtypes = [w.HANDLE, w.HANDLE]
k32.WaitForSingleObject.argtypes = [w.HANDLE, w.DWORD]
k32.GetExitCodeProcess.argtypes = [w.HANDLE, ctypes.POINTER(w.DWORD)]
k32.TerminateJobObject.argtypes = [w.HANDLE, w.UINT]
k32.ResumeThread.argtypes = [w.HANDLE]


def visible_windows_of(pids, desktop=None):
    """Visible windows owned by these processes, on the real desktop unless another is given."""
    found = []

    def check(hwnd, _):
        pid = w.DWORD()
        u32.GetWindowThreadProcessId(hwnd, ctypes.byref(pid))
        if pid.value in pids and u32.IsWindowVisible(hwnd):
            found.append(hwnd)
        return True

    callback = ENUM(check)
    if desktop:
        u32.EnumDesktopWindows(desktop, callback, 0)
    else:
        u32.EnumWindows(callback, 0)
    return found


def job_pids(job):
    buf = (ctypes.c_size_t * 130)()
    k32.QueryInformationJobObject(job, 3, buf, ctypes.sizeof(buf), None)
    listed = (ctypes.cast(buf, ctypes.POINTER(w.DWORD)))[1]
    return {int(buf[1 + i]) for i in range(min(listed, 128))}


def run(cmd, timeout=60, log=None, cwd=None, sandbox=True, as_player=False):
    desktop = u32.CreateDesktopW(DESKTOP, None, None, 0, GENERIC_ALL, None)
    if not desktop:  # never fall back to the visible desktop
        raise SystemExit(f"refusing to run: no hidden desktop (error {ctypes.get_last_error()})")

    cmd = [os.path.abspath(cmd[0]), *cmd[1:]]
    base = os.path.basename(cmd[0]).lower()
    if "godot" in base or "ironmeridian" in base:
        # Silent, and without screen-reader support, which crashes on an invisible desktop.
        quiet = [] if "--audio-driver" in cmd else ["--audio-driver", "Dummy"]
        quiet += [] if "--accessibility" in cmd else ["--accessibility", "disabled"]
        cmd = [cmd[0], *quiet, *cmd[1:]]

    env = dict(os.environ, MERIDIAN_HIDDEN="1")
    if as_player:
        env.pop("MERIDIAN_HIDDEN")
        env["MERIDIAN_SILENT"] = "1"
    if sandbox:  # keep saves and caches of test runs out of the user's profile
        env["APPDATA"] = os.path.join(
            tempfile.gettempdir() if "CLAUDE_JOB_DIR" not in os.environ else os.path.join(os.environ["CLAUDE_JOB_DIR"], "tmp"),
            "appdata_player" if as_player else "appdata",
        )
        os.makedirs(env["APPDATA"], exist_ok=True)
    env_block = "".join(f"{k}={v}\0" for k, v in sorted(env.items(), key=lambda p: p[0].upper())) + "\0"

    log = log or os.path.join(tempfile.gettempdir(), f"hidden_{os.getpid()}.log")
    import msvcrt

    out = open(log, "wb")
    handle = msvcrt.get_osfhandle(out.fileno())
    os.set_handle_inheritable(handle, True)

    si = STARTUPINFO(
        cb=ctypes.sizeof(STARTUPINFO), lpDesktop=f"WinSta0\\{DESKTOP}", dwFlags=STARTF_USESTDHANDLES, hStdOutput=handle, hStdError=handle
    )
    pi = PROCESS_INFORMATION()
    job = k32.CreateJobObjectW(None, None)
    limits = JOB_LIMITS(LimitFlags=0x2000)  # close everything when this script ends
    k32.SetInformationJobObject(job, 9, ctypes.byref(limits), ctypes.sizeof(limits))

    front, size = u32.GetForegroundWindow(), (u32.GetSystemMetrics(0), u32.GetSystemMetrics(1))
    line = ctypes.create_unicode_buffer(subprocess.list2cmdline(cmd))
    if not k32.CreateProcessW(
        None,
        line,
        None,
        None,
        True,
        CREATE_NO_WINDOW | BELOW_NORMAL | SUSPENDED | UNICODE_ENV,
        ctypes.create_unicode_buffer(env_block, len(env_block) + 1),
        cwd,
        ctypes.byref(si),
        ctypes.byref(pi),
    ):
        raise SystemExit(f"could not start {cmd[0]} (error {ctypes.get_last_error()})")
    k32.AssignProcessToJobObject(job, pi.hProcess)
    k32.ResumeThread(pi.hThread)

    start, leaked, hidden, focus_moved = time.time(), 0, 0, False
    while k32.WaitForSingleObject(pi.hProcess, 150) != 0 or as_player and job_pids(job):  # the game may start itself again
        if as_player:
            time.sleep(0.1)
        pids = job_pids(job)
        leaked = max(leaked, len(visible_windows_of(pids)))
        hidden = max(hidden, len(visible_windows_of(pids, desktop)))
        now = u32.GetForegroundWindow()
        if now != front:
            pid = w.DWORD()
            u32.GetWindowThreadProcessId(now, ctypes.byref(pid))
            focus_moved |= pid.value in pids
        if leaked:
            print("STOPPED: a window reached the real desktop")
            break
        if time.time() - start > timeout:
            print(f"STOPPED: over {timeout}s")
            break
    code = w.DWORD(259)
    k32.GetExitCodeProcess(pi.hProcess, ctypes.byref(code))
    k32.TerminateJobObject(job, 1)
    out.close()
    same = size == (u32.GetSystemMetrics(0), u32.GetSystemMetrics(1))
    audit = (
        f"[hidden] {time.time() - start:.1f}s exit={code.value if code.value != 259 else 'stopped'} | on real screen: {leaked} windows, "
        f"took focus: {'YES' if focus_moved else 'no'}, screen mode changed: {'no' if same else 'YES'} | on hidden desktop: {hidden}"
    )
    return code.value, log, audit


if __name__ == "__main__":
    args = sys.argv[1:]
    if "--" not in args:
        raise SystemExit(__doc__)
    split = args.index("--")
    opts, command = args[:split], args[split + 1 :]
    get = lambda name, default: opts[opts.index(name) + 1] if name in opts else default
    exit_code, path, summary = run(
        command, float(get("--timeout", 60)), get("--log", None), get("--cwd", None), "--no-sandbox" not in opts, "--as-player" in opts
    )
    with open(path, encoding="utf-8", errors="replace") as f:
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
        print(f.read().strip()[-int(get("--tail", 6000)) :])
    print(summary)
    sys.exit(0 if exit_code == 0 else 1)
