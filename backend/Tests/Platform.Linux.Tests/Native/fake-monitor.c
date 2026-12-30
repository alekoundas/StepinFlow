// Plays a monitor that the desktop shares: its picture as a PipeWire node, and the link to whoever asks
// for that node, which on a desktop the session manager makes.
// In C because PipeWire's format negotiation is SPA's inline header code, with no symbol to P/Invoke.
// NativeFakeMonitor.cs calls it.

#include <errno.h>
#include <stdbool.h>
#include <stdint.h>
#include <stdlib.h>
#include <string.h>

#include <pipewire/pipewire.h>
#include <spa/buffer/meta.h>
#include <spa/param/video/format-utils.h>
#include <spa/pod/builder.h>

#define EXPORT __attribute__((visibility("default")))

#define MAX_VIEWERS 8
#define MAX_FPS 60
#define NONE 0

// One message a tick at most. No desktop sends a second right behind the first.
#define TICK_NS (10 * SPA_NSEC_PER_MSEC)

// Room before the first row and after each, as a graphics card leaves.
#define ROOM_BEFORE 64
#define ROOM_AFTER_ROW 32

// What is wrong with its pictures, as NativeFakeMonitor.cs numbers it.
#define FLAW_CORRUPTED_HEADER 1
#define FLAW_CORRUPTED_IMAGE 2
#define FLAW_NO_STRIDE 3

// A program's node that may have asked for this one.
struct viewer {
    struct monitor *monitor;
    uint32_t id;
    uint32_t client;
    uint32_t port;
    bool is_for_this;
    struct pw_proxy *node;
    struct spa_hook listener;
    struct pw_proxy *link;
    struct spa_hook link_listener;
};

struct monitor {
    struct pw_thread_loop *loop;
    struct pw_context *context;
    struct pw_core *core;
    struct pw_registry *registry;
    struct spa_hook registry_listener;
    struct pw_stream *stream;
    struct spa_hook stream_listener;

    uint32_t port;
    struct viewer viewers[MAX_VIEWERS];

    uint32_t format;
    bool is_bare;
    bool is_watched;
    struct spa_rectangle agreed;
    int max_fps;

    uint8_t *pixels;
    int width;
    int height;
    struct spa_region part;
    int flaw;
    bool is_pointer_over;
    struct spa_point pointer;
    bool is_silent;

    bool is_picture_due;
    bool is_pointer_due;
};


// ================================================================
// What it sends
// ================================================================

static int stride_of(const struct monitor *monitor)
{
    return monitor->width * 4 + (monitor->flaw == FLAW_NO_STRIDE ? 0 : ROOM_AFTER_ROW);
}

// With no picture in it, it only says where the pointer is.
static void fill(const struct monitor *monitor, struct spa_buffer *buffer, bool has_picture)
{
    struct spa_data *image = &buffer->datas[0];
    size_t row = (size_t)monitor->width * 4;
    size_t stride = (size_t)stride_of(monitor);

    for (int y = 0; has_picture && y < monitor->height; y++)
        memcpy((uint8_t *)image->data + ROOM_BEFORE + (size_t)y * stride, monitor->pixels + (size_t)y * row, row);
    image->chunk->offset = ROOM_BEFORE;
    image->chunk->stride = monitor->flaw == FLAW_NO_STRIDE ? 0 : (int32_t)stride;
    image->chunk->size = has_picture ? (uint32_t)(stride * (size_t)monitor->height) : 0;
    image->chunk->flags = monitor->flaw == FLAW_CORRUPTED_IMAGE ? SPA_CHUNK_FLAG_CORRUPTED : 0;

    struct spa_meta_header *header = spa_buffer_find_meta_data(buffer, SPA_META_Header, sizeof(*header));
    if (header != NULL)
        header->flags = monitor->flaw == FLAW_CORRUPTED_HEADER ? SPA_META_HEADER_FLAG_CORRUPTED : 0;

    struct spa_meta_region *crop = spa_buffer_find_meta_data(buffer, SPA_META_VideoCrop, sizeof(*crop));
    if (crop != NULL)
        crop->region = monitor->part;

    struct spa_meta_cursor *cursor = spa_buffer_find_meta_data(buffer, SPA_META_Cursor, sizeof(*cursor));
    if (cursor != NULL) {
        cursor->id = monitor->is_pointer_over ? 1 : 0;
        cursor->position = monitor->pointer;
        cursor->bitmap_offset = 0;
    }
}

static void send_what_is_due(struct monitor *monitor)
{
    if (!monitor->is_picture_due && !monitor->is_pointer_due)
        return;

    // The buffers are still as big as the picture before.
    if (monitor->agreed.width != (uint32_t)monitor->width || monitor->agreed.height != (uint32_t)monitor->height)
        return;

    struct pw_buffer *buffer = pw_stream_dequeue_buffer(monitor->stream);
    if (buffer == NULL)
        return;

    fill(monitor, buffer->buffer, monitor->is_picture_due);
    monitor->is_picture_due = false;
    monitor->is_pointer_due = false;
    pw_stream_queue_buffer(monitor->stream, buffer);
}

// It is pushed at each tick, also with nothing new. One push can be too early for a program that just
// came, or get lost on a busy PC; the next then delivers what it left.
static void on_tick(void *data, uint64_t expirations)
{
    struct monitor *monitor = data;
    (void)expirations;

    if (!monitor->is_watched)
        return;

    send_what_is_due(monitor);
    pw_stream_trigger_process(monitor->stream);
}

static void on_state_changed(void *data, enum pw_stream_state old, enum pw_stream_state state, const char *error)
{
    struct monitor *monitor = data;
    (void)old;
    (void)error;

    monitor->is_watched = state == PW_STREAM_STATE_STREAMING;
}

static const struct spa_pod *offered_format(const struct monitor *monitor, struct spa_pod_builder *builder)
{
    return spa_pod_builder_add_object(builder,
        SPA_TYPE_OBJECT_Format, SPA_PARAM_EnumFormat,
        SPA_FORMAT_mediaType, SPA_POD_Id(SPA_MEDIA_TYPE_video),
        SPA_FORMAT_mediaSubtype, SPA_POD_Id(SPA_MEDIA_SUBTYPE_raw),
        SPA_FORMAT_VIDEO_format, SPA_POD_Id(monitor->format),
        SPA_FORMAT_VIDEO_size, SPA_POD_Rectangle(&SPA_RECTANGLE(monitor->width, monitor->height)),
        SPA_FORMAT_VIDEO_framerate, SPA_POD_Fraction(&SPA_FRACTION(0, 1)),
        SPA_FORMAT_VIDEO_maxFramerate, SPA_POD_CHOICE_RANGE_Fraction(
            &SPA_FRACTION(MAX_FPS, 1), &SPA_FRACTION(1, 1), &SPA_FRACTION(MAX_FPS, 1)));
}

static const struct spa_pod *offered_meta(struct spa_pod_builder *builder, uint32_t type, size_t size)
{
    return spa_pod_builder_add_object(builder,
        SPA_TYPE_OBJECT_ParamMeta, SPA_PARAM_Meta,
        SPA_PARAM_META_type, SPA_POD_Id(type),
        SPA_PARAM_META_size, SPA_POD_Int((int)size));
}

// Once the format is agreed: shared memory for the pictures, with what comes beside each.
static void on_param_changed(void *data, uint32_t id, const struct spa_pod *param)
{
    struct monitor *monitor = data;
    struct spa_video_info_raw agreed = { 0 };
    if (param == NULL || id != SPA_PARAM_Format || spa_format_video_raw_parse(param, &agreed) < 0)
        return;

    monitor->agreed = agreed.size;
    monitor->max_fps = (int)(agreed.max_framerate.num / agreed.max_framerate.denom);

    int stride = monitor->width * 4 + ROOM_AFTER_ROW;
    uint8_t buffer[1024];
    struct spa_pod_builder builder = SPA_POD_BUILDER_INIT(buffer, sizeof(buffer));
    const struct spa_pod *params[4];
    params[0] = spa_pod_builder_add_object(&builder,
        SPA_TYPE_OBJECT_ParamBuffers, SPA_PARAM_Buffers,
        SPA_PARAM_BUFFERS_buffers, SPA_POD_CHOICE_RANGE_Int(8, 3, 16),
        SPA_PARAM_BUFFERS_blocks, SPA_POD_Int(1),
        SPA_PARAM_BUFFERS_size, SPA_POD_Int(ROOM_BEFORE + stride * monitor->height),
        SPA_PARAM_BUFFERS_stride, SPA_POD_Int(stride),
        SPA_PARAM_BUFFERS_dataType, SPA_POD_CHOICE_FLAGS_Int(1 << SPA_DATA_MemFd));
    params[1] = offered_meta(&builder, SPA_META_Header, sizeof(struct spa_meta_header));
    params[2] = offered_meta(&builder, SPA_META_VideoCrop, sizeof(struct spa_meta_region));
    params[3] = offered_meta(&builder, SPA_META_Cursor, sizeof(struct spa_meta_cursor) + sizeof(struct spa_meta_bitmap) + 64 * 64 * 4);
    pw_stream_update_params(monitor->stream, params, monitor->is_bare ? 1 : 4);
}

static const struct pw_stream_events stream_events = {
    PW_VERSION_STREAM_EVENTS,
    .state_changed = on_state_changed,
    .param_changed = on_param_changed,
};


// ================================================================
// Who asks for it
// ================================================================

// A program that comes, or comes back, is shown the picture as it is. Before its link is ready it would
// miss it.
static void on_link_info(void *data, const struct pw_link_info *info)
{
    struct monitor *monitor = ((struct viewer *)data)->monitor;
    if (info->state == PW_LINK_STATE_ACTIVE && monitor->pixels != NULL && !monitor->is_silent)
        monitor->is_picture_due = true;
}

static const struct pw_link_events link_events = {
    PW_VERSION_LINK_EVENTS,
    .info = on_link_info,
};

// One at a time, once both have a port, which come in any order. A desktop gives each program a node of
// its own, and a node that two are linked to can crash PipeWire 1.6.2 as the first of them goes.
static void link_next(struct monitor *monitor)
{
    struct viewer *next = NULL;
    for (int i = 0; i < MAX_VIEWERS; i++) {
        struct viewer *viewer = &monitor->viewers[i];
        if (viewer->link != NULL)
            return;
        if (next == NULL && viewer->is_for_this && viewer->port != NONE)
            next = viewer;
    }
    if (next == NULL || monitor->port == NONE)
        return;

    struct pw_properties *properties = pw_properties_new(NULL, NULL);
    pw_properties_setf(properties, PW_KEY_LINK_OUTPUT_NODE, "%u", pw_stream_get_node_id(monitor->stream));
    pw_properties_setf(properties, PW_KEY_LINK_OUTPUT_PORT, "%u", monitor->port);
    pw_properties_setf(properties, PW_KEY_LINK_INPUT_NODE, "%u", next->id);
    pw_properties_setf(properties, PW_KEY_LINK_INPUT_PORT, "%u", next->port);
    next->link = pw_core_create_object(monitor->core, "link-factory", PW_TYPE_INTERFACE_Link, PW_VERSION_LINK, &properties->dict, 0);
    pw_link_add_listener((struct pw_link *)next->link, &next->link_listener, &link_events, next);
    pw_properties_free(properties);
}

// A program names the node it asks for, in node.target before PipeWire 0.3.64.
static void on_node_info(void *data, const struct pw_node_info *info)
{
    struct viewer *viewer = data;
    if ((info->change_mask & PW_NODE_CHANGE_MASK_PROPS) == 0)
        return;

    const char *target = spa_dict_lookup(info->props, "target.object");
    if (target == NULL)
        target = spa_dict_lookup(info->props, "node.target");

    const char *client = spa_dict_lookup(info->props, PW_KEY_CLIENT_ID);
    viewer->client = client != NULL ? (uint32_t)atoi(client) : NONE;

    viewer->is_for_this = target != NULL && (uint32_t)atoi(target) == pw_stream_get_node_id(viewer->monitor->stream);
    link_next(viewer->monitor);
}

static const struct pw_node_events node_events = {
    PW_VERSION_NODE_EVENTS,
    .info = on_node_info,
};

static void forget(struct viewer *viewer)
{
    spa_hook_remove(&viewer->listener);
    pw_proxy_destroy(viewer->node);
    if (viewer->link != NULL) {
        spa_hook_remove(&viewer->link_listener);
        pw_proxy_destroy(viewer->link);
    }
    memset(viewer, 0, sizeof(*viewer));
}

static void on_node_added(struct monitor *monitor, uint32_t id)
{
    for (int i = 0; i < MAX_VIEWERS; i++) {
        struct viewer *viewer = &monitor->viewers[i];
        if (viewer->node != NULL)
            continue;

        viewer->monitor = monitor;
        viewer->id = id;
        viewer->node = pw_registry_bind(monitor->registry, id, PW_TYPE_INTERFACE_Node, PW_VERSION_NODE, 0);
        pw_node_add_listener((struct pw_node *)viewer->node, &viewer->listener, &node_events, viewer);
        return;
    }
}

static void on_port_added(struct monitor *monitor, uint32_t id, uint32_t node)
{
    if (node == pw_stream_get_node_id(monitor->stream))
        monitor->port = id;

    for (int i = 0; i < MAX_VIEWERS; i++) {
        if (monitor->viewers[i].node != NULL && monitor->viewers[i].id == node)
            monitor->viewers[i].port = id;
    }
    link_next(monitor);
}

static void on_global(void *data, uint32_t id, uint32_t permissions, const char *type, uint32_t version, const struct spa_dict *props)
{
    struct monitor *monitor = data;
    (void)permissions;
    (void)version;

    if (strcmp(type, PW_TYPE_INTERFACE_Node) == 0)
        on_node_added(monitor, id);
    else if (strcmp(type, PW_TYPE_INTERFACE_Port) == 0)
        on_port_added(monitor, id, (uint32_t)atoi(spa_dict_lookup(props, PW_KEY_NODE_ID)));
}

static void on_global_removed(void *data, uint32_t id)
{
    struct monitor *monitor = data;
    for (int i = 0; i < MAX_VIEWERS; i++) {
        if (monitor->viewers[i].node != NULL && monitor->viewers[i].id == id)
            forget(&monitor->viewers[i]);
    }
    link_next(monitor);
}

static const struct pw_registry_events registry_events = {
    PW_VERSION_REGISTRY_EVENTS,
    .global = on_global,
    .global_remove = on_global_removed,
};


// ================================================================
// What NativeFakeMonitor.cs calls
// ================================================================

EXPORT void fake_monitor_close(struct monitor *monitor)
{
    pw_thread_loop_stop(monitor->loop);

    if (monitor->core != NULL) {
        for (int i = 0; i < MAX_VIEWERS; i++) {
            if (monitor->viewers[i].node != NULL)
                forget(&monitor->viewers[i]);
        }
        spa_hook_remove(&monitor->registry_listener);
        pw_proxy_destroy((struct pw_proxy *)monitor->registry);
        pw_stream_destroy(monitor->stream);
        pw_core_disconnect(monitor->core);
    }

    if (monitor->context != NULL)
        pw_context_destroy(monitor->context);
    pw_thread_loop_destroy(monitor->loop);
    free(monitor->pixels);
    free(monitor);
}

// Plugged in at the PipeWire of that socket, with nothing on it yet. A bare one sends its pictures and
// nothing beside them. NULL where there is no PipeWire.
EXPORT struct monitor *fake_monitor_open(const char *socket, uint32_t format, int width, int height, int is_bare)
{
    pw_init(NULL, NULL);

    struct monitor *monitor = calloc(1, sizeof(*monitor));
    monitor->format = format;
    monitor->width = width;
    monitor->height = height;
    monitor->is_bare = is_bare != 0;
    monitor->loop = pw_thread_loop_new("fake-monitor", NULL);
    monitor->context = pw_context_new(pw_thread_loop_get_loop(monitor->loop), NULL, 0);
    if (monitor->context != NULL)
        monitor->core = pw_context_connect(monitor->context, pw_properties_new(PW_KEY_REMOTE_NAME, socket, NULL), 0);
    if (monitor->core == NULL) {
        fake_monitor_close(monitor);
        return NULL;
    }

    monitor->stream = pw_stream_new(monitor->core, "fake-monitor", pw_properties_new(PW_KEY_MEDIA_CLASS, "Video/Source", NULL));
    pw_stream_add_listener(monitor->stream, &monitor->stream_listener, &stream_events, monitor);
    uint8_t buffer[1024];
    struct spa_pod_builder builder = SPA_POD_BUILDER_INIT(buffer, sizeof(buffer));
    const struct spa_pod *params[1] = { offered_format(monitor, &builder) };
    pw_stream_connect(monitor->stream, PW_DIRECTION_OUTPUT, PW_ID_ANY, PW_STREAM_FLAG_DRIVER | PW_STREAM_FLAG_MAP_BUFFERS, params, 1);

    monitor->registry = pw_core_get_registry(monitor->core, PW_VERSION_REGISTRY, 0);
    pw_registry_add_listener(monitor->registry, &monitor->registry_listener, &registry_events, monitor);

    struct timespec tick = { .tv_nsec = TICK_NS };
    struct pw_loop *loop = pw_thread_loop_get_loop(monitor->loop);
    pw_loop_update_timer(loop, pw_loop_add_timer(loop, on_tick, monitor), &tick, &tick, false);

    pw_thread_loop_start(monitor->loop);
    return monitor;
}

// Its node, or 0 until it has one that can be asked for.
EXPORT uint32_t fake_monitor_node(struct monitor *monitor)
{
    pw_thread_loop_lock(monitor->loop);
    uint32_t node = monitor->port != NONE ? pw_stream_get_node_id(monitor->stream) : NONE;
    pw_thread_loop_unlock(monitor->loop);
    return node;
}

// Another picture, width * 4 bytes a row. One of another size is another resolution, which each program
// agrees to first.
EXPORT void fake_monitor_show(struct monitor *monitor, const uint8_t *pixels, int width, int height)
{
    size_t size = (size_t)width * (size_t)height * 4;

    pw_thread_loop_lock(monitor->loop);
    bool is_resized = width != monitor->width || height != monitor->height;
    monitor->width = width;
    monitor->height = height;
    monitor->pixels = realloc(monitor->pixels, size);
    memcpy(monitor->pixels, pixels, size);
    monitor->is_picture_due = true;

    if (is_resized) {
        uint8_t buffer[1024];
        struct spa_pod_builder builder = SPA_POD_BUILDER_INIT(buffer, sizeof(buffer));
        const struct spa_pod *params[1] = { offered_format(monitor, &builder) };
        pw_stream_update_params(monitor->stream, params, 1);
    }
    pw_thread_loop_unlock(monitor->loop);
}

// The part of its next pictures that is the monitor.
EXPORT void fake_monitor_set_part(struct monitor *monitor, int x, int y, int width, int height)
{
    pw_thread_loop_lock(monitor->loop);
    monitor->part = SPA_REGION(x, y, (uint32_t)width, (uint32_t)height);
    pw_thread_loop_unlock(monitor->loop);
}

// What is wrong with its next pictures; 0 is nothing.
EXPORT void fake_monitor_set_flaw(struct monitor *monitor, int flaw)
{
    pw_thread_loop_lock(monitor->loop);
    monitor->flaw = flaw;
    pw_thread_loop_unlock(monitor->loop);
}

// Silent, it does not show the picture again to a program that comes back.
EXPORT void fake_monitor_set_silent(struct monitor *monitor, int is_silent)
{
    pw_thread_loop_lock(monitor->loop);
    monitor->is_silent = is_silent != 0;
    pw_thread_loop_unlock(monitor->loop);
}

EXPORT void fake_monitor_move_pointer(struct monitor *monitor, int is_over, int x, int y)
{
    pw_thread_loop_lock(monitor->loop);
    monitor->is_pointer_over = is_over != 0;
    monitor->pointer = SPA_POINT(x, y);
    monitor->is_pointer_due = true;
    pw_thread_loop_unlock(monitor->loop);
}

EXPORT int fake_monitor_is_watched(struct monitor *monitor)
{
    pw_thread_loop_lock(monitor->loop);
    bool is_watched = monitor->is_watched;
    pw_thread_loop_unlock(monitor->loop);
    return is_watched ? 1 : 0;
}

// How many pictures a second it was last asked for at most.
EXPORT int fake_monitor_max_fps(struct monitor *monitor)
{
    pw_thread_loop_lock(monitor->loop);
    int max_fps = monitor->max_fps;
    pw_thread_loop_unlock(monitor->loop);
    return max_fps;
}

// Tells every program that asked for it why it gets nothing, as the session manager does.
EXPORT void fake_monitor_refuse(struct monitor *monitor, const char *why)
{
    pw_thread_loop_lock(monitor->loop);
    for (int i = 0; i < MAX_VIEWERS; i++) {
        struct viewer *viewer = &monitor->viewers[i];
        if (!viewer->is_for_this)
            continue;

        struct pw_client *client = pw_registry_bind(monitor->registry, viewer->client, PW_TYPE_INTERFACE_Client, PW_VERSION_CLIENT, 0);
        pw_client_error(client, viewer->id, -ENOENT, why);
        pw_proxy_destroy((struct pw_proxy *)client);
    }
    pw_thread_loop_unlock(monitor->loop);
}

// Takes every program's own end away, as the session manager can.
EXPORT void fake_monitor_cut_off(struct monitor *monitor)
{
    pw_thread_loop_lock(monitor->loop);
    for (int i = 0; i < MAX_VIEWERS; i++) {
        if (monitor->viewers[i].is_for_this)
            pw_registry_destroy(monitor->registry, monitor->viewers[i].id);
    }
    pw_thread_loop_unlock(monitor->loop);
}

// Holds up the thread that stepinflow-screen.c takes its pictures on, as a very busy PC does. Its loop is
// the first thing in a struct screen. It is let go on the thread that held it up.
EXPORT void fake_monitor_hold_up(struct pw_thread_loop **screen)
{
    pw_thread_loop_lock(*screen);
}

EXPORT void fake_monitor_let_go(struct pw_thread_loop **screen)
{
    pw_thread_loop_unlock(*screen);
}
