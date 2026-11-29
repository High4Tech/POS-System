package tw.tools.scanner

import java.io.IOException

internal class ReceiverError(val status: Int) : IOException()
internal class PairingRevoked : IOException()

internal fun <T> renewPairing(refreshToken: String?, renew: (String) -> T): T {
    if (refreshToken == null) throw PairingRevoked()
    return try {
        renew(refreshToken)
    } catch (error: ReceiverError) {
        if (error.status == 401) throw PairingRevoked()
        throw error
    }
}
