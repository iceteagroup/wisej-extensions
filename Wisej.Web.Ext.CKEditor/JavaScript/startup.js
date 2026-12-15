//# sourceURL=wisej.web.ext.CKEditor.startup.js

/**
 * Initializes the widget.
 *
 * This function is called when the InitScript property of
 * wisej.web.Widget changes.
 *
 * "this" refers to the container which is a wisej.web.Widget instance.
 *
 * The widget has an inner container with id = "container" that can
 * be used referring to this.container.
 *
 */
this.init = function () {

	// destroy the previous instance, ckEditor cannot be altered after creation.
	if (this.editor) {

		this.editor.removeAllListeners();
		this.setDirty(false);
		this.editor.destroy();
		this.editor = null;
	}

	var me = this;

	// get the unique editor id.
	// replace - with _ to make it a valid identified when used
	// directly.
	var id = this.getId() + "_ckeditor";

	// create the dom child.
	this.container.innerHTML = "<textarea id=\"" + id + "\"></textarea>";

	// create the CKEditor instance using the options map generated on the server.
	var options = $options;
	var config = options.config;
	config.resize_enabled = false;
	config.removePlugins = config.removePlugins || "";
	CKEDITOR_BASEPATH = options.basePath;

	// hide the status bar.
	if (!options.showFooter)
		config.removePlugins += ",elementspath";

	// add the list of fonts, if defined.
	if (options.fonts && options.fonts.length > 0)
		config.font_names = options.fonts.join(";");

	// allow the assignment of HTML code to the editor by default.
	if (config.allowedContent == null)
		config.allowedContent = true;

	// register the external plugins, if any.
	if (options.externalPlugins)
		this.__registerPlugins(options.externalPlugins);

	// resize the tinyMCE editor when the widget is resized.
	this.addListener("resize", function (e) {
		this.__resizeEditor();
	}, this);

	// add the text property to the state variables returned to the server with any event.
	this.setStateProperties(this.getStateProperties().concat(["text"]));

	// create the editor instance.
	me.editor = me.widget = CKEDITOR.replace(id, config);

	// complete the initialization once the editor is fully loaded.
	me.editor.once("instanceReady", function (e) {

		// resize it to fit the container.
		me.__resizeEditor();

		// hide the toolbar.
		if (!options.showToolbar)
			me.hideToolbar();

		// inform the server widget that the editor is ready.
		me.fireWidgetEvent("load");

		// the editor exists now: let the server raise Load and send the queued calls.
		me.fireEvent("loaded");

		// inform the designer that we are ready to be rendered.
		if (wisej.web.DesignMode) {
			me.fireEvent("render");
		}

		me.editor.editable().on('click', function (e) {
			var link = e.data.getTarget().getAttribute("href");
			if (link && !wisej.web.DesignMode)
				me.fireWidgetEvent("linkClick", link);
		});

		// fire keyboard events from the editor.
		me.editor.editable().on('keypress', function (e) {
			me.fireEvent("keypress");
		});

		// fire keyboard events from the editor.
		me.editor.editable().on('keydown', function (e) {
			me.fireEvent("keydown");
		});

		// fire keyboard events from the editor.
		me.editor.editable().on('keyup', function (e) {
			me.fireEvent("keyup");
		});

		// forward Tab and Shift+Tab to the Wisej focus handler.
		// the editable area lives inside the editor's iframe: the keydown never reaches
		// the qooxdoo FocusHandler on the parent document, and the browser's own sequential
		// navigation leaves the iframe (tabindex 0) straight into the browser's UI because
		// every focusable Wisej widget sorts before it (tabindex >= 1).
		// priority 20 runs after the "tab" plugin (default 10) so table-cell navigation
		// and tabSpaces keep working: they cancel the event before it gets here.
		me.editor.on("key", function (e) {

			var keyCode = e.data.keyCode;
			if (keyCode == 9 || keyCode == CKEDITOR.SHIFT + 9) {

				var focusHandler = qx.ui.core.FocusHandler.getInstance();
				if (keyCode == 9)
					focusHandler.focusNext(me);
				else
					focusHandler.focusPrev(me);

				e.cancel();
			}

		}, null, null, 20);

		// focus the wrapper wisej widget.
		// IFrame editors cannot propagate pointer events to their container.
		me.editor.window.$.addEventListener('pointerdown', function (e) {
			me.fireWidgetEvent("focus");
		});

		me.fireEvent("initialized");
	});

	// mark the widget as "dirty" when it loses the focus in order to send back the content with the state.
	me.editor.on("blur", function () {
		me.setDirty(true);
	});

	me.editor.on("change", function () {
		me.setDirty(true);
	});

	// fire the "command" event on the server, when the users presses a toolbar button.
	me.editor.on("afterCommandExec", function (e) {

		// skip "applyFormatting", it's generated too often.
		if (e.data && e.data.name != "applyFormatting") {
			me.fireWidgetEvent("command", e.data.name);
		}
	});

	me.editor.on('mode', function () {
		if (this.mode === 'source') {
			var editable = me.editor.editable();
			editable.removeListener(editable, "input", _onInput);
			editable.attachListener(editable, 'input', _onInput);
		}

		function _onInput() {
			me.setDirty(true);
		}

	});
}

/**
 * Text property.
 *
 * Returns or sets the html text in the editable area.
 */
this.getText = function () {
	try {
		if (this.editor)
			return this.editor.getData();
	} catch (e) { }
}
this.setText = function (value) {
	try {

		if (!this.editor) {
			this.addListenerOnce("load", () => this.setText(value));
			return;
		}

		this.editor.editable().setHtml(value);
		this.updateState();
	} catch (e) { }
}

// applies the read only state.
this.setReadOnly = function (value) {
	try {

		if (!this.editor) {
			this.addListenerOnce("load", () => this.setReadOnly(value));
			return;
		}

		if (this.editor.readOnly != value)
			this.editor.setReadOnly(value);
			
	} catch (e) { }
}

/**
 * Replace the default implementation not to fire "render"
 * here, but after the editor has been rendered in the "loaded" event handler.
 */
this._onInitialized = function () {

	// do nothing here.
}

/**
 * Clean up when the widget is destroyed.
 */
this._onDestroyed = function () {

	if (this.editor) {
		this.editor.destroy();
		this.editor = null;
	}
}

// Resizes tinyMCE to fit the widget container.
this.__resizeEditor = function (second_pass) {

	var me = this;
	var insets = me.getInsets();
	if (this.editor)
		this.editor.resize(me.getWidth() - insets.left - insets.right, me.getHeight(), false);
}

// Registers the external plugins with the CKEditor library.
this.__registerPlugins = function (plugins) {

	if (plugins.length > 0) {
		for (var i = 0; i < plugins.length; i++) {
			var p = plugins[i];
			if (p && p.name && p.url && p.fileName) {

				var url = p.url;
				if (!qx.lang.String.endsWith(url, "/"))
					url += "/";

				var url = qx.util.Uri.getAbsolute(url);
				CKEDITOR.plugins.addExternal(p.name, url, p.fileName);
			}
		}
	}
}


/**
 * Executes commands to manipulate the contents of the editable region.
 *
 * @param command {String} The name of the command to execute.
 * @param argument {String} For commands which require an input argument, this is it.
 */
this.execCommand = function (command, argument) {

	if (!this.editor) {
		this.addListenerOnce("initialized", function (e) {
			this.execCommand(command, argument);
		});
		return;
	}

	try {

		this.editor.execCommand(command, argument);

		// update the text property on the server with the resulting HTML.
		// it's a delayed notification since the app may be executing a series of commands.
		var me = this;
		clearTimeout(this.__changeTextTimeout);
		this.__changeTextTimeout = setTimeout(function () {
			me.fireWidgetEvent("changeText", me.editor.getData());
		}, 10);

	} catch (e) { }
}

/**
 * Enables or disables a command in the toolbar.
 *
 * @param name {String | Array} name of the command to enable/disable.
 * @param enable {Boolean} true to enable or false to disable the command.
 */
this.enableCommand = function (name, enable) {

	if (!this.editor) {
		this.addListenerOnce("initialized", function (e) {
			this.enableCommand(name, enable);
		});
		return;
	}

	if (name instanceof Array) {
		var names = name;
		for (var i = 0; i < names.length; i++) {

			var command = this.editor.commands[names[i]];
			if (command && command.enable && command.disable) {
				enable ? command.enable() : command.disable();
			}
		}
	}
	else {
		var command = this.editor.commands[name];
		if (command && command.enable && command.disable) {
			enable ? command.enable() : command.disable();
		}
	}
}

/**
 * Focus this widget when using the keyboard. This is
 * mainly thought for the advanced qooxdoo keyboard handling
 * and should not be used by the application developer.
 *
 * @internal
 */
this.tabFocus = function () {
	if (this.editor) {
		this.editor.focus();
		this.fireWidgetEvent("focus");
	}
}

/**
 * Focus this widget.
 */
this.focus = function () {
	if (this.editor) {
		this.editor.focus();
		this.fireWidgetEvent("focus");
	}
}

/**
 * Hides the toolbar.
 */
this.hideToolbar = function () {
	if (!this.editor) {
		var me = this;
		this.addListenerOnce("initialized", function () {
			me.hideToolbar();
		});
		return;
	}

	this.getContentElement().getDomElement().getElementsByClassName("cke_top")[0].style.display = "none"

	this.__resizeEditor();
}