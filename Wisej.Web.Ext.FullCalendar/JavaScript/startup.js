//# sourceURL=wisej.web.ext.FullCalendar.startup.js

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
this.init = function (options) {

	// prepare the configuration map.
	// [$]options is a placeholder that is replaced with the options
	// map configured in Wisej.Web.Ext.FullCalendar.
	options = options || {};
	qx.lang.Object.mergeWith(options, $options, true);
	options.header = false;
	options.timezone = "local";
	options.height = this.getHeight();

	// without a fixed "now" the calendar follows the clock: the server sends its UTC offset
	// and the current time is read here, as the wall-clock time of the server.
	if (options.nowUtcOffset != null) {
		var nowUtcOffset = options.nowUtcOffset;
		options.now = function () {
			return moment().utcOffset(nowUtcOffset).format("YYYY-MM-DDTHH:mm:ss.SSS");
		};
	}
	delete options.nowUtcOffset;

	var me = this;

	if (qx.core.Environment.get("qx.rtl.supported"))
		options.isRTL = this.getRtl() == true;

	//  translate our themed colors.
	this.__colorMgr = qx.theme.manager.Color.getInstance();
	this.__resolveColors(options);

	if (!wisej.web.DesignMode) {

		// attach our event handler to fire the event back to the server.
		options.events = this.loadEvents.bind(this);
		options.dayClick = this.onDayClick.bind(this);
		options.eventDrop = this.onEventDrop.bind(this);
		options.eventClick = this.onEventClick.bind(this);
		options.eventResize = this.onEventResize.bind(this);
		options.eventMouseover = this.onEventMouseEnter.bind(this);
		options.eventMouseout = this.onEventMouseLeave.bind(this);

		// initializes the tooltip system.
		if (options.showEventToolTips) {

			// listen to mouse over and out to show/hide the tooltip.
			options.eventMouseover = this.onEventMouseOver.bind(this);
			options.eventMouseout = this.onEventMouseOut.bind(this);

			// instantiate timers to manage the shared tooltip.
			this.__showTimer = new qx.event.Timer();
			this.__showTimer.addListener("interval", this.__onShowInterval, this);
			this.__hideTimer = new qx.event.Timer();
			this.__hideTimer.addListener("interval", this.__onHideInterval, this);

			// retrieve the shared tooltip instance.
			this.__tooltipManager = qx.ui.tooltip.Manager.getInstance();
			this.__sharedTooltip = this.__tooltipManager.getSharedTooltip();
		}

		// attach our event handler to fire the event back to the server.
		options.events = this.loadEvents.bind(this);
		options.dayClick = this.onDayClick.bind(this);
		options.eventDrop = this.onEventDrop.bind(this);
		options.eventClick = this.onEventClick.bind(this);
		options.eventResize = this.onEventResize.bind(this);

		// in case the widget is not visible, wait for the "appear" event and render again.
		if (this.calendar == null)
			this.addListener("appear", function (e) {
				this.calendar.render();

				// force the calendar to scroll, because it's ignored the second time it's rendered.
				if (options.scrollTime)
					this.forceScrollTime(options.scrollTime)
			}, this);
	}

	// use our localized day and month names.
	var locale = qx.locale.Manager.getInstance().getLocale();
	options.dayNames = qx.util.Serializer.toNativeObject(qx.locale.Date.getDayNames("wide", locale));
	options.dayNamesShort = qx.util.Serializer.toNativeObject(qx.locale.Date.getDayNames("abbreviated", locale));
	options.monthNames = qx.util.Serializer.toNativeObject(qx.locale.Date.getMonthNames("wide", locale));
	options.monthNamesShort = qx.util.Serializer.toNativeObject(qx.locale.Date.getMonthNames("abbreviated", locale));

	// first creation?
	if (this.calendar == null) {

		// attach to "resize" to autoresize the calendar to fill the widget container.
		this.addListener("resize", function (e) {
			if (me.calendar) {
				var size = e.getData();
				me.calendar.option("height", size.height);
			}
		});

		// attach to "drop" to handle objects dropped on the calendar.
		this.addListener("drop", this.onItemDrop);

		// attach to "contextmenu" to generate right DayClick events.
		this.addListener("contextmenu", this.onRightClick);

		// rightToLeft support.
		this.addListener("changeRtl", function (e) {

			if (!qx.core.Environment.get("qx.rtl.supported"))
				return;
			var rtl = e.getData();
			if (rtl != null)
				this.calendar.option("isRTL", rtl);

		}, this);

		// create the data store that will retrieve the
		// events from the widget using the IWisejDataStore implementation.
		if (!wisej.web.DesignMode)
			this.__dataStore = new wisej.DataStore(this.getId());
	}

	// destroy the previous FullCalendar instance and recreate it with the new options.
	if (this.calendar != null) {
		this.calendar.destroy();
	}

	// patch the fullCalendar class to handle right clicks.
	this.__patchHandlers();

	this.calendar = this.widget = new $.fullCalendar.Calendar($(this.container), options);
	this.calendar.render();

	// save the current date in order to fire "currentDateChanged".
	this.__currentDate = this.calendar.getDate();

	// notify that the calendar is created.
	this.fireEvent("initialized");

}

this.forceScrollTime = function (time) {
	var scroller = $(this.container).find('.fc-scroller'); // the scrollable container
	var parts = time.split(':');
	var hours = parseInt(parts[0], 10) || 0;
	var minutes = parseInt(parts[1], 10) || 0;

	// calculate scrollTop based on slot height
	var slotHeight = $(this.container).find('.fc-slats tr:first').height(); // pixel height of one 30-min slot
	var minutesFromMidnight = (hours * 60) + minutes;
	var pixelsPerMinute = slotHeight / 30; // default slot is 30 minutes
	var scrollTop = minutesFromMidnight * pixelsPerMinute;

	scroller.scrollTop(scrollTop);
}

/**
 * Release related objects.
 */
this._onDestroyed = function () {

	this._disposeObjects("__dataStore", "__hideTimer", "__showTimer");
}

/**
 * Patches the EventPointing.prototype.bindToEl method to add support right clicks.
 */
this.__patchHandlers = function () {

	try {
		$.fullCalendar.EventPointing.prototype.bindToEl = function (el) {
			var component = this.component;
			component.bindSegHandlerToEl(el, 'click', this.handleClick.bind(this));
			component.bindSegHandlerToEl(el, 'contextmenu', this.handleClick.bind(this));
			// Restore the native mouseenter/mouseleave bindings that we previously accidentally blew away
			component.bindSegHandlerToEl(el, 'mouseenter', this.handleMouseover.bind(this));
			component.bindSegHandlerToEl(el, 'mouseleave', this.handleMouseout.bind(this));
		}
	}
	catch (ex) { }
}

/**
 * Executes the specified method with the specified arguments on the calendar widget.
 */
this.exec = function () {

	// defer if the calendar is not created yet.
	if (!this.calendar) {
		var args = arguments;
		this.addListenerOnce("initialized", function (e) {
			this.exec.apply(this, args);
		});
		return;
	}

	var name = arguments[0];
	var func = this.calendar[name];
	if (func instanceof Function) {

		if (arguments.length == 1) {
			func.call(this.calendar);
		}
		else {
			func.apply(this.calendar, Array.prototype.slice.call(arguments, 1));
		}

		if (this.__currentDate != this.calendar.getDate()) {
			this.__currentDate = this.calendar.getDate();
			this.fireWidgetEvent("currentDateChanged", this.__currentDate.toDate());
		}
	}
	else {
		Wisej.Core.logError("FullCalendar", "Method not found:", name);
	}
}

/**
 * Resolves themed colors recursively.
 */
this.__resolveColors = function (data) {

	if (data == null || data instanceof Function)
		return;

	if (data instanceof Array) {
		for (var i = 0; i < data.length; i++) {
			this.__resolveColors(data[i]);
		}
		return;
	}

	var colorMgr = this.__colorMgr;

	for (var name in data) {

		// it's a color, resolve it.
		if (qx.lang.String.endsWith(name, "Color")) {

			data[name] = colorMgr.resolve(data[name]);
			continue;
		}

		// it's an array, go through all elements.
		var array = data[name];
		if (array instanceof Array && array.length > 0) {
			for (var i = 0; i < array.length; i++) {
				this.__resolveColors(array[i]);
			}

			continue;
		}

		// re-enter for child objects.
		var object = data[name];
		if (object instanceof Object) {
			this.__resolveColors(object);
		}
	}
}

/**
 * Re-fetches the current view's events from all sources.
 */
this.refetchEvents = function () {

	if (this.calendar)
		this.calendar.refetchEvents();
}

/**
 * Loads the events from the server.
 */
this.loadEvents = function (start, end, timezone, callback) {

	var args = {
		start: start.local().toDate(),
		end: end.local().toDate()
	};

	this.__dataStore.getDataRows(args, function (data) {

		data = data || [];
		this.__resolveColors(data);
		callback(data);

	}, this);

}

/**
 * Fires "eventDrop" when an event is dragged from one location to another.
 */
this.onEventDrop = function (event, delta) {

	var allDay = !event.start.hasTime();

	if (!allDay && !event.end) {
		var duration = moment.duration(this.calendar.option("defaultTimedEventDuration"));
		event.end = event.start.clone().add(duration);
	}
	else if (allDay && !event.end) {
		event.end = event.start.clone();
	}

	var start = event.start.local().toDate();
	var end = event.end.local().toDate();

	this.fireWidgetEvent("eventDrop", {
		id: event.id,
		start: start,
		end: end,
		allDay: allDay,
		resourceId: event.resourceId
	});
}

/**
 * Fires "eventResize" when the duration of an event is changed.
 */
this.onEventResize = function (event) {

	var allDay = !event.start.hasTime();

	if (allDay && !event.end) {
		event.end = event.start.clone();
	}

	var start = event.start.local().toDate();
	var end = event.end.local().toDate();

	this.fireWidgetEvent("eventResize", {
		id: event.id,
		start: start,
		end: end,
		allDay: allDay
	});
}

/**
 * Initializes the tooltip system.
 */
this.__initTooltipSystem = function (options) {

	if (options.showEventToolTips) {

		// listen to mouse over and out to show/hide the tooltip.
		options.eventMouseover = this.onEventMouseOver.bind(this);
		options.eventMouseout = this.onEventMouseOut.bind(this);

		// instantiate timers to manage the shared tooltip.
		this.__showTimer = new qx.event.Timer();
		this.__showTimer.addListener("interval", this.__onShowInterval, this);
		this.__hideTimer = new qx.event.Timer();
		this.__hideTimer.addListener("interval", this.__onHideInterval, this);

		// retrieve the shared tooltip instance.
		this.__tooltipManager = qx.ui.tooltip.Manager.getInstance();
		this.__sharedTooltip = this.__tooltipManager.getSharedTooltip();
	}
}

/**
 * Handles the "eventMouseover" event.
 */
this.onEventMouseOver = function (event, ev) {

	// Use currentTarget (the event segment) instead of target: FullCalendar
	// delegates mouseenter, so ev.target may be an inner span (e.g. .fc-time or
	// .fc-title) whose unclipped offsetWidth extends past the visible, clipped
	// .fc-content box, which shifted the tooltip off-center of the event.
	this.__tooltipEl = ev.currentTarget;

	const text = event.toolTipText ?? event.title;
	this.__sharedTooltip.set({
		label: text,
		opener: this
	});

	this.__tooltipManager.resetCurrent();

	// we manage the tooltip outside of the default manager since
	// in this case we don't have a widget for each entry in the calendar.
	this.__showTimer.startWith(this.__sharedTooltip.getShowTimeout());
}

/**
 * Handles the "eventMouseout" event.
 */
this.onEventMouseOut = function (event) {

	this.__hideTimer.stop();
	this.__showTimer.stop();
	this.__tooltipEl = null;
	this.__tooltipTarget = null;
	this.__sharedTooltip.exclude();
}

this.__onShowInterval = function (e) {

	if (!this.__tooltipEl)
		return;

	this.__showTimer.stop();
	this.__hideTimer.stop();
	this.__sharedTooltip.show();

	// Flush pending layout/appearance queues before placing the tooltip: right
	// after show() the tooltip's bounds may still reflect the PREVIOUS label's
	// size (queue flush is otherwise deferred to the next tick), so the first
	// placement can center on a stale width and visibly snap into place a
	// frame later once the liveupdate interval re-measures it.
	qx.ui.core.queue.Manager.flush();

	this.__sharedTooltip.placeToElement(this.__tooltipEl, true);
	this.__hideTimer.startWith(this.__sharedTooltip.getHideTimeout());
}

this.__onHideInterval = function (e) {

	this.__hideTimer.stop();

	if (!this.__tooltipManager.getCurrent())
		this.__sharedTooltip.exclude();
}

// timer to detect single or double clicks.
this.__singleClickTimer = 0;

/**
 * Fires "eventClick" or "eventDblClick" when an event is clicked.
 */
this.onEventClick = function (calEvent, ev, view) {

	var me = this;
	var type = "eventClick";
	var data = {
		id: calEvent.id,
		button: ev.button, x: ev.pageX, y: ev.pageY
	};

	// stop propagation or we may get a second right-click.
	if (ev.button == 2) {
		ev.preventDefault();
		ev.stopPropagation();
	}

	// detect double clicks.
	clearTimeout(this.__singleClickTimer);
	if (this.__singleClickTimer > 0) {

		type = "eventDblClick";
		me.__singleClickTimer = 0;
		me.fireWidgetEvent(type, data);
	}
	else {

		this.__singleClickTimer = setTimeout(function () {

			me.__singleClickTimer = 0;
			me.fireWidgetEvent(type, data);

		}, 250);
	}
}

/**
 * Fires "eventClick" or "eventDblClick" when an event is clicked.
 */
this.onEventMouseEnter = function (calEvent, ev, view) {

	var me = this;
	var type = "eventMouseEnter";
	var data = {
		id: calEvent.id,
		button: ev.button, x: ev.pageX, y: ev.pageY
	};

	me.fireWidgetEvent(type, data);

	// Handle tooltips if enabled
	if (this.__sharedTooltip) {
		// Use currentTarget (the event segment) instead of target: see
		// the matching comment in onEventMouseOver.
		this.__tooltipEl = ev.currentTarget;

		const text = calEvent.toolTipText ?? calEvent.title;
		this.__sharedTooltip.set({
			label: text,
			opener: this
		});

		this.__tooltipManager.resetCurrent();

		// we manage the tooltip outside of the default manager since
		// in this case we don't have a widget for each entry in the calendar.
		this.__showTimer.startWith(this.__sharedTooltip.getShowTimeout());
	}
}

/**
 * Fires "eventClick" or "eventDblClick" when an event is clicked.
 */
this.onEventMouseLeave = function (calEvent, ev, view) {

	var me = this;
	var type = "eventMouseLeave";
	var data = {
		id: calEvent.id,
		button: ev.button, x: ev.pageX, y: ev.pageY
	};

	me.fireWidgetEvent(type, data);

	// Handle tooltips if enabled
	if (this.__hideTimer) {
		this.__hideTimer.stop();
		this.__showTimer.stop();
		this.__tooltipEl = null;
		this.__tooltipTarget = null;
		if (this.__sharedTooltip)
			this.__sharedTooltip.exclude();
	}
}

/**
 * Fires "dayClick" when a user clicks on a day.
 */
this.onDayClick = function (date, ev, view) {

	var me = this;
	var type = "dayClick";
	var day = date.local().toDate();
	if (!date.hasTime())
		day = new Date(date.year(), date.month(), date.date());
	var data = {
		date: day,
		button: ev.button, x: ev.pageX, y: ev.pageY
	};

	// detect double clicks.
	clearTimeout(this.__singleClickTimer);
	if (this.__singleClickTimer > 0) {

		type = "dayDblClick";
		me.__singleClickTimer = 0;
		me.fireWidgetEvent(type, data);
	}
	else {

		this.__singleClickTimer = setTimeout(function () {

			me.__singleClickTimer = 0;
			me.fireWidgetEvent(type, data);

		}, 250);
	}
}

/**
 * Returns the footprint (date range and resource) at the specified page coordinates,
 * or null when there is no date at that location.
 */
this.__getFootprintAt = function (x, y) {

	var view = this.calendar.view;

	// hitsNeeded() measures all the grids in the current view, whichever they are.
	// it has to be done every time: the coordinates change when the view scrolls.
	view.hitsNeeded();
	try {

		// only the grid that was hit knows its date.
		var hit = view.queryHit(x, y);
		return hit ? hit.component.getSafeHitFootprint(hit) : null;

	} finally {

		view.hitsNotNeeded();
	}
}

/**
 * Fires "itemDrop" when a wisej widget is dropped on  the calendar.
 */
this.onItemDrop = function (e) {

	// determine the time of the drop.
	var x = e.getDocumentLeft();
	var y = e.getDocumentTop();
	try {

		var footprint = this.__getFootprintAt(x, y);
		if (!footprint)
			return;

		var date = this.calendar.footprintToDateProfile(footprint).start;
		var day = date.toDate();
		if (!date.hasTime())
			day = new Date(date.year(), date.month(), date.date());

		this.fireWidgetEvent("itemDrop", {
			date: day,
			x: x, y: y,
			target: e.getDragTarget(),
			resourceId: footprint.resourceId
		});
	} catch (ex) {

		Wisej.Core.logError(ex);
	}
}

/**
 * Fires "dayClick" on right clicks (contextmenu) events on a day cell.
 */
this.onRightClick = function (e) {

	// determine the time of the drop.
	var x = e.getDocumentLeft();
	var y = e.getDocumentTop();
	try {

		var footprint = this.__getFootprintAt(x, y);
		if (!footprint)
			return;

		var date = this.calendar.footprintToDateProfile(footprint).start;
		var day = date.toDate();
		if (!date.hasTime())
			day = new Date(date.year(), date.month(), date.date());

		this.fireWidgetEvent("dayClick", {
			date: day,
			button: 2,
			x: x, y: y
		});

	} catch (ex) {

		Wisej.Core.logError(ex);
	}
}
