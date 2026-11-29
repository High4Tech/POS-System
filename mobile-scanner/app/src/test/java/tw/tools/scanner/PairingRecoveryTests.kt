package tw.tools.scanner

import org.junit.Assert.*
import org.junit.Test
import java.io.IOException

class PairingRecoveryTests {
    @Test fun expiredAccessRenewsUsingTheSavedPairing() {
        assertEquals("new access", renewPairing("saved refresh") { refresh ->
            assertEquals("saved refresh", refresh)
            "new access"
        })
    }

    @Test fun temporaryFailuresDoNotMeanUnpaired() {
        for (failure in listOf(IOException("network unavailable"), ReceiverError(503), ReceiverError(403))) {
            val result = runCatching { renewPairing("saved refresh") { throw failure } }
            assertSame(failure, result.exceptionOrNull())
            assertFalse(result.exceptionOrNull() is PairingRevoked)
        }
    }

    @Test fun onlyRejectedOrMissingPairingNeedsPairingAgain() {
        assertTrue(runCatching { renewPairing("revoked") { throw ReceiverError(401) } }.exceptionOrNull() is PairingRevoked)
        assertTrue(runCatching { renewPairing(null) { fail("Missing credentials cannot renew") } }.exceptionOrNull() is PairingRevoked)
    }
}
