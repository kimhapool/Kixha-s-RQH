package com.openrad.mobile

import com.openrad.mobile.model.AppSettings
import org.junit.Test
import org.junit.Assert.*

class NTVpnTest {
    @Test fun userOptIn() {
        val defaults = AppSettings()
        assertFalse(defaults.autoConnect)
        assertFalse(defaults.outgoingBroadcasts)
        assertTrue(defaults.autoReconnect)
        assertEquals("NT-Android",defaults.nodeName)
    }
    @Test fun refusalDoesNotRepeatPrivateInput() {
        val generic = messageKo("private-room · network password authentication failed")
        assertFalse(generic.contains("private-room"))
        assertTrue(generic.contains("비밀번호"))
    }
    @Test fun interruptionAndFinalErrorAreDistinct() {
        assertTrue(messageKo("Connection lost: TCP stream closed. Retrying…").contains("다시 연결하고"))
        assertFalse(messageKo("Connection failed: TCP stream closed").contains("다시 연결하고"))
    }
}
