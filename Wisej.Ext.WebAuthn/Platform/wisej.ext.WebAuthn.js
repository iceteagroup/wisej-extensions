//#Minify=Off
///////////////////////////////////////////////////////////////////////////////
//
// (C) 2022 ICE TEA GROUP LLC - ALL RIGHTS RESERVED
//
//
//
// ALL INFORMATION CONTAINED HEREIN IS, AND REMAINS
// THE PROPERTY OF ICE TEA GROUP LLC AND ITS SUPPLIERS, IF ANY.
// THE INTELLECTUAL PROPERTY AND TECHNICAL CONCEPTS CONTAINED
// HEREIN ARE PROPRIETARY TO ICE TEA GROUP LLC AND ITS SUPPLIERS
// AND MAY BE COVERED BY U.S. AND FOREIGN PATENTS, PATENT IN PROCESS, AND
// ARE PROTECTED BY TRADE SECRET OR COPYRIGHT LAW.
//
// DISSEMINATION OF THIS INFORMATION OR REPRODUCTION OF THIS MATERIAL
// IS STRICTLY FORBIDDEN UNLESS PRIOR WRITTEN PERMISSION IS OBTAINED
// FROM ICE TEA GROUP LLC.
//
///////////////////////////////////////////////////////////////////////////////

/**
 * wisej.ext.WebAuthn
 * 
 * Provides a wrapper for Web Authentication API.
 * See https://developer.mozilla.org/en-US/docs/Web/API/Web_Authentication_API.
 */
qx.Class.define("wisej.ext.WebAuthn", {

	type: "static",
	extend: qx.core.Object,

	statics: {

		/**
		 * Detects whether a platform-authenticator is available for the user.
		 **/
		isUserVerifyingPlatformAuthenticatorAvailable: function () {
			return (async function () {
				return await PublicKeyCredential.isUserVerifyingPlatformAuthenticatorAvailable();
			})();
        },

		/**
		 * Creates a new Credential instance based on the provided options, or null 
		 * if no Credential object can be created.
		 * 
		 * @param {any} challenge Random string for validating the request.
		 * @param {any} rp Relaying Party (rp), the organization responsible for registering and authenticating the user: {id, name}.
		 * @param {any} user Information about the user currently registering.
		 * @param {any} pubKeyCredParams Array describing what public key types are acceptable to the server.
		 * @param {any} authenticatorSelection "platform" (Windows Hello) vs "cross-platform" (Yubikey) required.
		 * @param {any} timeout The time in milliseconds that the user has to respond to a prompt for registration.
		 * @param {any} attestation allows servers to indicate how important the attestation data is to this registration event.
		 */
		create: function (challenge, rp, user, pubKeyCredParams, authenticatorSelection, timeout, attestation) {
			var me = this;
			return (async function () {
				var configuration = {
					publicKey: {
						challenge: me._base64ToUint8Array(challenge),
						// name is a required WebIDL member, so send it even when empty; keep id only when set.
						rp: Object.assign({ name: rp.name == null ? "" : rp.name }, rp.id ? { id: rp.id } : null),
						user: {
							// UTF-8, the encoding _processResponse decodes the user handle with.
							id: new TextEncoder().encode(user.id),
							displayName: user.displayName,
							name: user.name
						},
						pubKeyCredParams: pubKeyCredParams,
						authenticatorSelection: me._compact(authenticatorSelection),
						timeout: timeout,
						attestation: attestation
					}
				};

				try {
					var credentials = await navigator.credentials.create(configuration);
					return me._processResponse(credentials);
				} catch (ex) {
					return ex.message;
				}
			})();
		},

		/**
		 * Gets an assertion that verifies the user has a private key.
		 * 
		 * @param {any} challenge Random string for validating the request.
		 * @param {any} credentials Which credential the server would like the user to authenticate with.
		 * @param {any} timeout The time in milliseconds that the user has to respond to a prompt for registration.
		 * @param {String?} rpId The Relying Party ID the credential was registered with; the page's host when empty.
		 * @param {String?} userVerification "discouraged", "preferred" or "required"; the browser's default when empty.
		 */
		get: function (challenge, credentials, timeout, rpId, userVerification) {
			var me = this;
			return (async function () {

				var allowCredentials = undefined;
				if (credentials) {
					allowCredentials =
						credentials.map(c => ({ type: c.type, transports: c.transports ?? [], id: me._base64ToUint8Array(c.id) }))
				}

				var publicKey = {
					challenge: me._base64ToUint8Array(challenge),
					allowCredentials,
					timeout: timeout
				};

				if (rpId)
					publicKey.rpId = rpId;
				if (userVerification)
					publicKey.userVerification = userVerification;

				try {
					var assertion = await navigator.credentials.get({ publicKey });
					return me._processResponse(assertion);
				} catch (ex) {
					return ex.message;
				}
			})();
		},

		/**
		 * Converts the given data into a response format usable by the server.
		 * 
		 * @param {any} data The credential response.
		 */
		_processResponse: function (data) {

			// parse client data.
			var decoder = new TextDecoder("utf-8");

			var clientDataJSON = data.response.clientDataJSON;
			var clientDataBase64 = this._arrayBufferToBase64(clientDataJSON);
			var clientDataText = decoder.decode(clientDataJSON);
			var clientData = JSON.parse(clientDataText);
			var type = clientData.type;

			var authenticatorAttachment = data.authenticatorAttachment;
			var authenticatorDataBase64;
			var authenticatorData;
			var attestationObject;
			var attestationObjectBase64;
			var signature;
			var userHandle;

			// the server reads the client data and the authenticator data from the raw
			// base64 values; the parsed copies are only used here and for the public key.
			switch (type) {
				case "webauthn.create":

					attestationObjectBase64 = this._arrayBufferToBase64(data.response.attestationObject);
					attestationObject = CBOR.decode(data.response.attestationObject);
					authenticatorDataBase64 = this._arrayBufferToBase64(attestationObject.authData);
					authenticatorData = this._parseAuthenticatorData(attestationObject.authData);
					break;

				case "webauthn.get":

					var authData = data.response.authenticatorData;
					authenticatorDataBase64 = this._arrayBufferToBase64(authData);
					authenticatorData = this._parseAuthenticatorData(authData);

					signature = this._arrayBufferToBase64(data.response.signature);

					if (data.response.userHandle != null)
						userHandle = decoder.decode(data.response.userHandle);

					break;
			}

			return {
				signature,
				userHandle,
				clientData,
				clientDataBase64,
				authenticatorData,
				authenticatorAttachment,
				authenticatorDataBase64,
				attestationObjectBase64
			};
		},

		/**
		 * Returns a copy of the object without the null, undefined and empty-string members:
		 * the WebAuthn dictionaries reject them (null is not a valid enumeration value).
		 * 
		 * @param {any} object
		 */
		_compact: function (object) {
			if (object == null || typeof object !== "object")
				return object;

			var copy = {};
			for (var name in object) {
				var value = object[name];
				if (value != null && value !== "")
					copy[name] = value;
			}
			return copy;
		},

		/**
		 * Converts an ArrayBuffer to a base64 encoded value.
		 * 
		 * @param {any} arrayBuffer
		 */
		_arrayBufferToBase64: function (arrayBuffer) {
			return btoa(String.fromCharCode.apply(null, new Uint8Array(arrayBuffer)));
		},

		/**
		 * Converts base64 encoded data to a Uint8Array.
		 * 
		 * @param {any} base64
		 */
		_base64ToUint8Array: function (base64) {
			// standard base64 or base64url, with or without padding.
			var s = String(base64).replace(/-/g, "+").replace(/_/g, "/");
			while (s.length % 4)
				s += "=";
			return new Uint8Array(atob(s).split("").map(function (c) { return c.charCodeAt(0); }))
		},

		/**
		 * Parses data from the given authenticator data into a human-readable format.
		 * 
		 * @param {any} authData Authenticator data.
		 */
		_parseAuthenticatorData: function (authData) {

			// an ArrayBuffer for "get", a Uint8Array (from CBOR) for "create": use one representation.
			authData = new Uint8Array(authData);

			var rpIdHash = this._arrayBufferToBase64(authData.slice(0, 32));

			// parse the flags: bit 0 UP, bit 1 reserved, bit 2 UV, bit 3 BE, bit 4 BS, bit 6 AT, bit 7 ED.
			// see: https://w3c.github.io/webauthn/#authdata-flags.
			var flagsBuffer = new Uint8Array(authData.slice(32, 33))[0];

			var userPresentFlag = this._isBitOn(flagsBuffer, 0);
			var userVerifiedFlag = this._isBitOn(flagsBuffer, 2);
			var backupEligibilityFlag = this._isBitOn(flagsBuffer, 3);
			var backupStateFlag = this._isBitOn(flagsBuffer, 4);
			var attestedCredentialDataFlag = this._isBitOn(flagsBuffer, 6);
			var extensionDataFlag = this._isBitOn(flagsBuffer, 7);

			// parse the signature counter: bytes 33-36, unsigned 32-bit big-endian.
			var signCount = 0;
			var signCountBytes = new Uint8Array(authData.slice(33, 37));
			if (signCountBytes.length === 4)
				signCount = new DataView(signCountBytes.buffer, signCountBytes.byteOffset, 4).getUint32(0, false);

			// parse attestedCredentialData, if available.
			var attestedCredentialData = attestedCredentialDataFlag ? this._parseAttestedCredentialData(authData) : null;

			// TODO: parse extension data, if available.

			// see: https://w3c.github.io/webauthn/#sctn-authenticator-data.
			return {
				rpIdHash,
				signCount,
				flags: {
					userPresentFlag,
					backupStateFlag,
					userVerifiedFlag,
					extensionDataFlag,
					backupEligibilityFlag,
					attestedCredentialDataFlag,
				},
				attestedCredentialData
			};
		},

		/**
		 * Parses public key data if it's included.
		 * 
		 * @param {any} authData The authenticator data.
		 * @returns The public key data including public key and credential id.
		 */
		_parseAttestedCredentialData: function (authData) {

			var publicKey = {};

			var dataView = new DataView(new ArrayBuffer(2));

			// first parse the credential id.
			var idLenBytes = authData.slice(53, 55);

			idLenBytes.forEach((value, index) => dataView.setUint8(index, value));

			var credentialIdLength = dataView.getUint16();
			var credentialId = this._arrayBufferToBase64(authData.slice(55, 55 + credentialIdLength));

			// use the credential id length to calculate where the public key starts. The key is one CBOR
			// item; the extension outputs (flag ED) may follow it and are not parsed.
			var publicKeyBytes = authData.slice(55 + credentialIdLength);
			publicKey = CBOR.decode(publicKeyBytes.buffer, undefined, undefined, { offset: 0 });

			var keys = Object.keys(publicKey);
			for (var i = 0; i < keys.length; i++) {
				var key = keys[i];
				var value = publicKey[key];
				if (value instanceof Uint8Array) {
					publicKey[key] = this._arrayBufferToBase64(value);
				}
			}

			return { publicKey, credentialId };
		},

		/**
		 * Checks whether a particular bit is set.
		 * 
		 * @param {any} number
		 * @param {any} index
		 */
		_isBitOn: function (number, index) {
			return Boolean(number & (1 << index));
		}
	}
});
