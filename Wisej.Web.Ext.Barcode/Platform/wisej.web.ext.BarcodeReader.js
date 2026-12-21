///////////////////////////////////////////////////////////////////////////////
//
// (C) 2020 ICE TEA GROUP LLC - ALL RIGHTS RESERVED
//
// Author: Levie Rufenacht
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
 * wisej.web.ext.Barcode
 *
 * This component uses the zxing js library (https://github.com/zxing-js/library)
 * to integrate real time barcode scanning into your application.
 */
qx.Class.define("wisej.web.ext.BarcodeReader", {

	extend: qx.core.Object,

	// All Wisej components must include this mixin
	// to provide services to the Wisej core.
	include: [wisej.mixin.MWisejComponent],

	construct: function () {

		this.base(arguments);

		wisej.utils.Loader.load([
			{
				id: "ZXing.BrowserMultiFormatReader",
				url: "resource.wx/Wisej.Web.Ext.Barcode/JavaScript/ZXing.BrowserMultiFormatReader.min.js"
			}
		]);
	},

	properties: {

		/**
		 * ScanMode property.
		 * 
		 * The scan mode of the camera (Continuous or Once)
		 */
		scanMode: { init: "automatic", check: ["automatic", "automaticOnce", "manual"], apply: "_applyScanMode" },

		/**
		 * Camera property.
		 * 
		 * Assigns the barcode scanner to the camera.
		 */
		camera: { init: null, nullable: true, transform: "_transformComponent", apply: "_applyCamera" }
	},

	members: {

		// automatic barcode reader.
		codeReader: null,

		// separate barcode reader for processing scanImage requests.
		cameraReader: null,

		// a start of the automatic barcode reader is scheduled.
		__startPending: false,

		/**
		 * Applies the new camera instance.
		 * @param {any} value The new camera instance.
		 */
		_applyCamera: function (value) {

			if (value) {

				var video = value.getMediaObject();
				var videoID = "camera_" + this.getId();
				video.id = videoID;

				this._applyScanMode(this.getScanMode());
			}
		},

		/**
		 * Starts or stops recording of barcode events.
		 * @param {any} value The scan mode.
		 */
		_applyScanMode: function (value) {

			if (value !== "manual")
				this.__startMonitoringLater();
			else
				this.stopMonitoring();
		},

		/**
		 * Starts the automatic barcode reader once, after all the properties of the
		 * same update are applied: the camera and the scan mode may change together, in any order.
		 */
		__startMonitoringLater: function () {

			if (this.__startPending)
				return;

			this.__startPending = true;
			qx.event.Timer.once(function () {

				this.__startPending = false;

				if (!this.isDisposed())
					this.startMonitoring();

			}, this, 0);
		},

		/**
		 * Attaches to the Camera property and starts recording scan events.
		 **/
		startMonitoring: function () {

			// checked every time: the scan mode may have changed while waiting for ZXing or for the camera.
			if (this.getScanMode() === "manual")
				return;

			if (!this.codeReader && typeof ZXing == "undefined") {
				qx.event.Timer.once(this.startMonitoring, this, 100);
				return;
			}

			var camera = this.getCamera();
			if (!camera)
				return;

			var video = camera.getMediaObject();
			var videoId = video.id;
			var stream = video.srcObject;

			// if the video source isn't ready yet, schedule a callback.
			if (!stream) {
				qx.event.Timer.once(this.startMonitoring, this, 100);
				return;
			}

			var me = this;
			var deviceId = stream.getTracks()[0].getCapabilities().deviceId;
			var codeReader = this.codeReader = this.codeReader || new ZXing.BrowserMultiFormatReader();

			camera.deactivateCamera();
			codeReader.decodeFromVideoDevice(deviceId, videoId, function (result, error) {

				// the scan mode may have changed while ZXing was opening the camera,
				// it ignores a request to stop received before it starts decoding.
				if (me.getScanMode() === "manual") {
					codeReader.stopContinuousDecode();
					return;
				}

				if (result) {

					me.fireDataEvent("scanSuccess", result.text);

					if (me.getScanMode() !== "automatic")
						me.codeReader.stopContinuousDecode();
				}
			});
		},

		/**
		 * Stops recording barcode events.
		 **/
		stopMonitoring: function () {

			if (this.codeReader)
				this.codeReader.stopContinuousDecode();
		},

		/**
		 * Scans the last image from the attached camera.
		 * Fires success / error.
		 **/
		scanImage: function () {

			if (!this.cameraReader && typeof ZXing == "undefined") {
				qx.event.Timer.once(this.scanImage, this, 100);
				return;
			}

			var camera = this.getCamera();
			var video = camera.getMediaObject();

			var stream = video.srcObject;
			if (stream) {

				if (!this.cameraReader)
					this.cameraReader = new ZXing.BrowserMultiFormatReader();

				var deviceId = stream.getTracks()[0].getCapabilities().deviceId;

				var me = this;
				this.cameraReader.decodeFromVideoDevice(deviceId, video.id, function (result, error) {

					if (error) {
						me.fireDataEvent("scanError", error.message);
					} else {
						me.fireDataEvent("scanSuccess", result.text);
					}

					me.cameraReader.stopContinuousDecode();
				});
				
			} else {
				this.fireDataEvent("scanError", "Couldn't capture an image from the camera.");
			}
		},

		/**
		 * Resets the scanner when ScanMode = "automaticOnce".
		 **/
		resetScanner: function () {

			if (this.getScanMode() === "automaticOnce")
				this.startMonitoring();
		}
	},

	/**
	 * Performs cleanup by stopping barcode scanners.
	 **/
	destruct: function () {

		if (this.codeReader) {
			this.codeReader.stopContinuousDecode();
			this.codeReader = null;
		}
		
		if (this.cameraRecorder) {
			this.cameraRecorder.stopContinuousDecode();
			this.cameraRecorder = null;
		}
	}
});