// Test Integrity JS Module for EduAptitude
let dotNetHelper = null;
let integrityConfig = null;
let isAway = false;
let awayStartTime = null;
let lastReportTime = 0;
let isInitialized = false;

export function initIntegrity(dotNetRef, config) {
    dotNetHelper = dotNetRef;
    integrityConfig = config || {};
    isAway = false;
    awayStartTime = null;
    lastReportTime = 0;
    isInitialized = true;

    if (integrityConfig.detectTabSwitch) {
        document.addEventListener('visibilitychange', handleVisibilityChange);
        window.addEventListener('blur', handleWindowBlur);
        window.addEventListener('focus', handleWindowFocus);
    }

    if (integrityConfig.blockCopyPaste) {
        document.addEventListener('contextmenu', handleContextMenu, true);
        document.addEventListener('copy', handleCopyCutPaste, true);
        document.addEventListener('cut', handleCopyCutPaste, true);
        document.addEventListener('paste', handleCopyCutPaste, true);
        document.addEventListener('selectstart', handleSelectStart, true);
        document.addEventListener('dragstart', handleDragStart, true);
        window.addEventListener('keydown', handleKeydown, true);
    }

    if (integrityConfig.requireFullscreen) {
        document.addEventListener('fullscreenchange', handleFullscreenChange);
        document.addEventListener('webkitfullscreenchange', handleFullscreenChange);
        document.addEventListener('mozfullscreenchange', handleFullscreenChange);
        document.addEventListener('MSFullscreenChange', handleFullscreenChange);
    }

    return {
        fullscreenSupported: isFullscreenSupported()
    };
}

export function isFullscreenSupported() {
    return !!(
        document.fullscreenEnabled ||
        document.webkitFullscreenEnabled ||
        document.mozFullScreenEnabled ||
        document.msFullscreenEnabled
    );
}

export function isFullscreen() {
    return !!(
        document.fullscreenElement ||
        document.webkitFullscreenElement ||
        document.mozFullScreenElement ||
        document.msFullscreenElement
    );
}

export async function requestFullscreen() {
    try {
        const elem = document.documentElement;
        if (elem.requestFullscreen) {
            await elem.requestFullscreen();
            return true;
        } else if (elem.webkitRequestFullscreen) {
            await elem.webkitRequestFullscreen();
            return true;
        } else if (elem.mozRequestFullScreen) {
            await elem.mozRequestFullScreen();
            return true;
        } else if (elem.msRequestFullscreen) {
            await elem.msRequestFullscreen();
            return true;
        }
        return false;
    } catch (e) {
        console.warn('requestFullscreen error:', e);
        return false;
    }
}

export async function exitFullscreen() {
    try {
        if (!isFullscreen()) return;
        if (document.exitFullscreen) {
            await document.exitFullscreen();
        } else if (document.webkitExitFullscreen) {
            await document.webkitExitFullscreen();
        } else if (document.mozCancelFullScreen) {
            await document.mozCancelFullScreen();
        } else if (document.msExitFullscreen) {
            await document.msExitFullscreen();
        }
    } catch (e) {
        console.warn('exitFullscreen error:', e);
    }
}

function handleVisibilityChange() {
    if (document.hidden) {
        markCandidateAway('visibilitychange: hidden');
    } else {
        markCandidateReturned('visibilitychange: visible');
    }
}

function handleWindowBlur() {
    markCandidateAway('window blur');
}

function handleWindowFocus() {
    markCandidateReturned('window focus');
}

function markCandidateAway(source) {
    if (!isAway) {
        isAway = true;
        awayStartTime = Date.now();
    }
}

function markCandidateReturned(source) {
    if (isAway) {
        isAway = false;
        const now = Date.now();
        const timeSpentAway = awayStartTime ? Math.max(0, (now - awayStartTime) / 1000) : 0;
        awayStartTime = null;

        // Client debounce: avoid duplicate report within 1000ms
        if (now - lastReportTime > 1000) {
            lastReportTime = now;
            if (dotNetHelper) {
                dotNetHelper.invokeMethodAsync('OnClientIntegrityViolation', 'TabSwitch', timeSpentAway, `Candidate switched tab or window blurred (${source})`);
            }
        }
    }
}

function handleFullscreenChange() {
    if (!integrityConfig || !integrityConfig.requireFullscreen) return;
    if (!isFullscreen()) {
        const now = Date.now();
        if (now - lastReportTime > 1000) {
            lastReportTime = now;
            if (dotNetHelper) {
                dotNetHelper.invokeMethodAsync('OnClientFullscreenExit');
            }
        }
    }
}

function handleContextMenu(e) {
    e.preventDefault();
    logBlockedAction('Right-click context menu');
}

function handleCopyCutPaste(e) {
    e.preventDefault();
    logBlockedAction(e.type);
}

function handleSelectStart(e) {
    if (e.target && e.target.closest && e.target.closest('.allow-select')) {
        return;
    }
    e.preventDefault();
}

function handleDragStart(e) {
    e.preventDefault();
}

function handleKeydown(e) {
    const isCtrlOrCmd = e.ctrlKey || e.metaKey;
    const key = (e.key || '').toUpperCase();

    // Block Ctrl+C, Ctrl+V, Ctrl+X, Ctrl+A, Ctrl+U, Ctrl+S, Ctrl+P
    if (isCtrlOrCmd && ['C', 'V', 'X', 'A', 'U', 'S', 'P'].includes(key)) {
        e.preventDefault();
        e.stopPropagation();
        logBlockedAction(`Shortcut Ctrl+${key}`);
        return;
    }

    // F12 or DevTools shortcuts: Ctrl+Shift+I, Ctrl+Shift+J, Ctrl+Shift+C
    if (key === 'F12' || (isCtrlOrCmd && e.shiftKey && ['I', 'J', 'C'].includes(key))) {
        e.preventDefault();
        e.stopPropagation();
        logBlockedAction(`DevTools shortcut ${key}`);
        return;
    }
}

function logBlockedAction(action) {
    if (dotNetHelper) {
        dotNetHelper.invokeMethodAsync('OnClientActionBlocked', action);
    }
}

export function disposeIntegrity() {
    isInitialized = false;
    document.removeEventListener('visibilitychange', handleVisibilityChange);
    window.removeEventListener('blur', handleWindowBlur);
    window.removeEventListener('focus', handleWindowFocus);

    document.removeEventListener('contextmenu', handleContextMenu, true);
    document.removeEventListener('copy', handleCopyCutPaste, true);
    document.removeEventListener('cut', handleCopyCutPaste, true);
    document.removeEventListener('paste', handleCopyCutPaste, true);
    document.removeEventListener('selectstart', handleSelectStart, true);
    document.removeEventListener('dragstart', handleDragStart, true);
    window.removeEventListener('keydown', handleKeydown, true);

    document.removeEventListener('fullscreenchange', handleFullscreenChange);
    document.removeEventListener('webkitfullscreenchange', handleFullscreenChange);
    document.removeEventListener('mozfullscreenchange', handleFullscreenChange);
    document.removeEventListener('MSFullscreenChange', handleFullscreenChange);

    dotNetHelper = null;
    integrityConfig = null;
    isAway = false;
    awayStartTime = null;
}
