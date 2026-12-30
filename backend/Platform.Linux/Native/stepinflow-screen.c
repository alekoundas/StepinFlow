// The ScreenCast streams through PipeWire, with the newest image of each kept to copy out.
// In C because PipeWire's format negotiation is SPA's inline header code, with no symbol to P/Invoke.
// NativeScreen.cs calls it.

#include "stepinflow-common.h"

#include <fcntl.h>
#include <pthread.h>
#include <stdbool.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <unistd.h>

#include <pipewire/pipewire.h>
#include <spa/buffer/meta.h>
#include <spa/param/video/format-utils.h>
#include <spa/pod/builder.h>
#include <spa/utils/result.h>

#define MAX_STREAMS 16
#define CURSOR_META_SIZE(width, height) \
    (sizeof(struct spa_meta_cursor) + sizeof(struct spa_meta_bitmap) + (width) * (height) * 4)

// What sflw_screen_state answers, as NativeScreen.cs names them.
#define STATE_FAILED -1
#define STATE_CONNECTING 0
#define STATE_PAUSED 1
#define STATE_STREAMING 2

struct stream {
    uint32_t node_id;
    struct pw_loop *loop;
    struct pw_stream *pw_stream;
    struct spa_hook listener;
    struct spa_video_info_raw format;

    // The rest is read from other threads, under lock.
    pthread_mutex_t lock;
    int state;
    char error[256];

    // The newest image: a buffer held back from the stream until a newer one comes, so an image is
    // copied only when a screenshot asks for it. Its rows start at held_pixels, held_stride apart.
    struct pw_buffer *held;
    const uint8_t *held_pixels;
    int held_stride;

    // The newest image copied out, rows of width * 4 bytes, where the stream took the held buffer
    // back, as on a new format.
    uint8_t *pixels;
    size_t capacity;
    bool is_copied;

    int width;
    int height;
    uint32_t video_format;
    uint64_t sequence;

    // From the cursor metadata, in the stream's pixels.
    bool cursor_known;
    int cursor_x;
    int cursor_y;
};

struct screen {
    struct pw_thread_loop *loop;
    struct pw_context *context;
    struct pw_core *core;
    struct spa_hook core_listener;
    struct pw_registry *registry;
    struct spa_hook registry_listener;

    pthread_mutex_t lock;
    char error[256];

    int stream_count;
    struct stream streams[MAX_STREAMS];
};

static void on_core_error(void *data, uint32_t id, int seq, int res, const char *message)
{
    struct screen *screen = data;
    (void)seq;

    if (id != PW_ID_CORE)
        return;

    pthread_mutex_lock(&screen->lock);
    snprintf(screen->error, sizeof(screen->error), "PipeWire failed: %s (%s)",
             message != NULL ? message : "no message", spa_strerror(res));
    pthread_mutex_unlock(&screen->lock);
}

static const struct pw_core_events core_events = {
    PW_VERSION_CORE_EVENTS,
    .error = on_core_error,
};

// The desktop takes a monitor's node away as it stops sharing it, such as one that is unplugged. Its
// stream only pauses, so the last image would stand for good.
static void on_node_gone(void *data, uint32_t id)
{
    struct screen *screen = data;

    for (int i = 0; i < screen->stream_count; i++) {
        if (screen->streams[i].node_id != id)
            continue;

        pthread_mutex_lock(&screen->lock);
        snprintf(screen->error, sizeof(screen->error), "The desktop stopped sharing a monitor.");
        pthread_mutex_unlock(&screen->lock);
    }
}

static const struct pw_registry_events registry_events = {
    PW_VERSION_REGISTRY_EVENTS,
    .global_remove = on_node_gone,
};

static void set_state(struct stream *stream, int state, const char *error)
{
    pthread_mutex_lock(&stream->lock);
    stream->state = state;
    if (error != NULL)
        snprintf(stream->error, sizeof(stream->error), "%s", error);
    pthread_mutex_unlock(&stream->lock);
}

static void on_state_changed(void *data, enum pw_stream_state old, enum pw_stream_state state, const char *error)
{
    struct stream *stream = data;
    (void)old;

    switch (state) {
    case PW_STREAM_STATE_ERROR:
        set_state(stream, STATE_FAILED, error != NULL ? error : "The screen's stream failed.");
        break;
    case PW_STREAM_STATE_UNCONNECTED:
        set_state(stream, STATE_FAILED, "The screen's stream ended.");
        break;
    case PW_STREAM_STATE_CONNECTING:
        set_state(stream, STATE_CONNECTING, NULL);
        break;
    case PW_STREAM_STATE_PAUSED:
        set_state(stream, STATE_PAUSED, NULL);
        break;
    case PW_STREAM_STATE_STREAMING:
        set_state(stream, STATE_STREAMING, NULL);
        break;
    }
}

// Once the format is agreed: images in shared memory, which the CPU reads without a copy back from
// the graphics card, with the header, crop and cursor metadata beside them.
static void on_param_changed(void *data, uint32_t id, const struct spa_pod *param)
{
    struct stream *stream = data;
    uint32_t media_type;
    uint32_t media_subtype;

    if (param == NULL || id != SPA_PARAM_Format)
        return;
    if (spa_format_parse(param, &media_type, &media_subtype) < 0)
        return;
    if (media_type != SPA_MEDIA_TYPE_video || media_subtype != SPA_MEDIA_SUBTYPE_raw)
        return;
    if (spa_format_video_raw_parse(param, &stream->format) < 0)
        return;

    uint8_t buffer[1024];
    struct spa_pod_builder builder = SPA_POD_BUILDER_INIT(buffer, sizeof(buffer));
    const struct spa_pod *params[4];

    params[0] = spa_pod_builder_add_object(&builder,
        SPA_TYPE_OBJECT_ParamBuffers, SPA_PARAM_Buffers,
        SPA_PARAM_BUFFERS_dataType, SPA_POD_CHOICE_FLAGS_Int((1 << SPA_DATA_MemPtr) | (1 << SPA_DATA_MemFd)));
    params[1] = spa_pod_builder_add_object(&builder,
        SPA_TYPE_OBJECT_ParamMeta, SPA_PARAM_Meta,
        SPA_PARAM_META_type, SPA_POD_Id(SPA_META_Header),
        SPA_PARAM_META_size, SPA_POD_Int(sizeof(struct spa_meta_header)));
    params[2] = spa_pod_builder_add_object(&builder,
        SPA_TYPE_OBJECT_ParamMeta, SPA_PARAM_Meta,
        SPA_PARAM_META_type, SPA_POD_Id(SPA_META_VideoCrop),
        SPA_PARAM_META_size, SPA_POD_Int(sizeof(struct spa_meta_region)));
    params[3] = spa_pod_builder_add_object(&builder,
        SPA_TYPE_OBJECT_ParamMeta, SPA_PARAM_Meta,
        SPA_PARAM_META_type, SPA_POD_Id(SPA_META_Cursor),
        SPA_PARAM_META_size, SPA_POD_CHOICE_RANGE_Int(
            CURSOR_META_SIZE(64, 64), CURSOR_META_SIZE(1, 1), CURSOR_META_SIZE(512, 512)));

    pw_stream_update_params(stream->pw_stream, params, 4);
}

// Holds the buffer as the newest image and returns the one it replaces, for the caller to give back
// to the stream; returns the buffer itself where its image does not fit in it.
static struct pw_buffer *hold_image(struct stream *stream, struct pw_buffer *newest)
{
    struct spa_buffer *buffer = newest->buffer;
    struct spa_data *data = &buffer->datas[0];
    int width = (int)stream->format.size.width;
    int height = (int)stream->format.size.height;
    int left = 0;
    int top = 0;

    struct spa_meta_region *crop = spa_buffer_find_meta_data(buffer, SPA_META_VideoCrop, sizeof(*crop));
    if (crop != NULL && spa_meta_region_is_valid(crop)) {
        left = crop->region.position.x;
        top = crop->region.position.y;
        width = (int)crop->region.size.width;
        height = (int)crop->region.size.height;
    }

    int stride = data->chunk->stride > 0 ? data->chunk->stride : (int)stream->format.size.width * 4;
    if (width <= 0 || height <= 0 || left < 0 || top < 0)
        return newest;

    size_t end = (size_t)data->chunk->offset + (size_t)(top + height - 1) * (size_t)stride + (size_t)(left + width) * 4;
    if (end > data->maxsize)
        return newest;

    pthread_mutex_lock(&stream->lock);

    struct pw_buffer *replaced = stream->held;
    stream->held = newest;
    stream->held_pixels = (const uint8_t *)data->data + data->chunk->offset + (size_t)top * (size_t)stride + (size_t)left * 4;
    stream->held_stride = stride;
    stream->width = width;
    stream->height = height;
    stream->video_format = stream->format.format;
    stream->sequence++;

    pthread_mutex_unlock(&stream->lock);
    return replaced;
}

// The stream takes its buffers back on a new format, as a new rate brings: the held image is copied
// out first, so a screenshot still has it until the next one comes.
static void on_remove_buffer(void *data, struct pw_buffer *buffer)
{
    struct stream *stream = data;

    pthread_mutex_lock(&stream->lock);

    if (stream->held == buffer) {
        size_t row = (size_t)stream->width * 4;
        size_t needed = row * (size_t)stream->height;

        if (stream->capacity < needed) {
            uint8_t *grown = realloc(stream->pixels, needed);
            if (grown != NULL) {
                stream->pixels = grown;
                stream->capacity = needed;
            }
        }

        stream->is_copied = stream->capacity >= needed;
        if (stream->is_copied) {
            for (int y = 0; y < stream->height; y++)
                memcpy(stream->pixels + (size_t)y * row, stream->held_pixels + (size_t)y * (size_t)stream->held_stride, row);
        }

        stream->held = NULL;
        stream->held_pixels = NULL;
    }

    pthread_mutex_unlock(&stream->lock);
}

static void take_buffer(struct stream *stream, struct pw_buffer *newest)
{
    struct spa_buffer *buffer = newest->buffer;

    // An id of 0 means the pointer is not over this stream.
    struct spa_meta_cursor *cursor = spa_buffer_find_meta_data(buffer, SPA_META_Cursor, sizeof(*cursor));
    if (cursor != NULL) {
        pthread_mutex_lock(&stream->lock);
        stream->cursor_known = spa_meta_cursor_is_valid(cursor);
        if (stream->cursor_known) {
            stream->cursor_x = cursor->position.x;
            stream->cursor_y = cursor->position.y;
        }
        pthread_mutex_unlock(&stream->lock);
    }

    // A buffer with no image in it only moved the cursor.
    struct spa_meta_header *header = spa_buffer_find_meta_data(buffer, SPA_META_Header, sizeof(*header));
    bool corrupted = header != NULL && (header->flags & SPA_META_HEADER_FLAG_CORRUPTED);
    struct spa_data *image = &buffer->datas[0];

    // Held until a newer image comes; what it replaces, or a buffer with no image, goes back.
    struct pw_buffer *given_back = newest;
    if (!corrupted && image->data != NULL && image->chunk->size > 0 && !(image->chunk->flags & SPA_CHUNK_FLAG_CORRUPTED))
        given_back = hold_image(stream, newest);

    if (given_back != NULL)
        pw_stream_queue_buffer(stream->pw_stream, given_back);
}

// Each in turn: the last may only have moved the cursor, with the newest image in the one before it.
static int take_waiting(struct spa_loop *loop, bool async, uint32_t seq, const void *data, size_t size, void *user_data)
{
    struct stream *stream = user_data;
    struct pw_buffer *next;
    (void)loop;
    (void)async;
    (void)seq;
    (void)data;
    (void)size;

    // Closed meanwhile.
    if (stream->pw_stream == NULL)
        return 0;

    while ((next = pw_stream_dequeue_buffer(stream->pw_stream)) != NULL)
        take_buffer(stream, next);
    return 0;
}

// Called on PipeWire's own thread, which a busy PC hardly holds up: a buffer that is not received before
// the next one comes is lost. It waits in the stream's queue until the loop's thread has its turn.
static void on_process(void *data)
{
    struct stream *stream = data;
    pw_loop_invoke(stream->loop, take_waiting, 0, NULL, 0, false, stream);
}

static const struct pw_stream_events stream_events = {
    PW_VERSION_STREAM_EVENTS,
    .state_changed = on_state_changed,
    .param_changed = on_param_changed,
    .remove_buffer = on_remove_buffer,
    .process = on_process,
};

EXPORT void sflw_screen_close(struct screen *screen);

// Connects to PipeWire through the descriptor ScreenCast.OpenPipeWireRemote gave. The descriptor
// stays the caller's: PipeWire gets a copy.
EXPORT struct screen *sflw_screen_open(int fd, char *error, int error_size)
{
    int own_fd = fcntl(fd, F_DUPFD_CLOEXEC, 3);
    if (own_fd < 0) {
        copy_text(error, error_size, "The PipeWire descriptor could not be copied.");
        return NULL;
    }

    pw_init(NULL, NULL);

    struct screen *screen = calloc(1, sizeof(*screen));
    if (screen == NULL) {
        close(own_fd);
        copy_text(error, error_size, "Out of memory.");
        return NULL;
    }
    pthread_mutex_init(&screen->lock, NULL);

    screen->loop = pw_thread_loop_new("stepinflow-screen", NULL);
    if (screen->loop != NULL)
        screen->context = pw_context_new(pw_thread_loop_get_loop(screen->loop), NULL, 0);
    if (screen->context == NULL || pw_thread_loop_start(screen->loop) < 0) {
        close(own_fd);
        copy_text(error, error_size, "PipeWire's loop could not start.");
        sflw_screen_close(screen);
        return NULL;
    }

    pw_thread_loop_lock(screen->loop);
    screen->core = pw_context_connect_fd(screen->context, own_fd, NULL, 0);
    if (screen->core != NULL) {
        pw_core_add_listener(screen->core, &screen->core_listener, &core_events, screen);
        screen->registry = pw_core_get_registry(screen->core, PW_VERSION_REGISTRY, 0);
        pw_registry_add_listener(screen->registry, &screen->registry_listener, &registry_events, screen);
    }
    pw_thread_loop_unlock(screen->loop);

    if (screen->core == NULL) {
        copy_text(error, error_size, "PipeWire refused the descriptor OpenPipeWireRemote gave.");
        sflw_screen_close(screen);
        return NULL;
    }

    return screen;
}

// Any 32-bit layout the CPU can read as it is, at most max_fps images a second: a game changes the
// screen all the time, and each image is a copy off the graphics card.
static const struct spa_pod *enum_format(struct spa_pod_builder *builder, int max_fps)
{
    return spa_pod_builder_add_object(builder,
        SPA_TYPE_OBJECT_Format, SPA_PARAM_EnumFormat,
        SPA_FORMAT_mediaType, SPA_POD_Id(SPA_MEDIA_TYPE_video),
        SPA_FORMAT_mediaSubtype, SPA_POD_Id(SPA_MEDIA_SUBTYPE_raw),
        SPA_FORMAT_VIDEO_format, SPA_POD_CHOICE_ENUM_Id(5,
            SPA_VIDEO_FORMAT_BGRx, SPA_VIDEO_FORMAT_BGRx, SPA_VIDEO_FORMAT_BGRA,
            SPA_VIDEO_FORMAT_RGBx, SPA_VIDEO_FORMAT_RGBA),
        SPA_FORMAT_VIDEO_size, SPA_POD_CHOICE_RANGE_Rectangle(
            &SPA_RECTANGLE(1920, 1080), &SPA_RECTANGLE(1, 1), &SPA_RECTANGLE(16384, 16384)),
        SPA_FORMAT_VIDEO_framerate, SPA_POD_Fraction(&SPA_FRACTION(0, 1)),
        SPA_FORMAT_VIDEO_maxFramerate, SPA_POD_CHOICE_RANGE_Fraction(
            &SPA_FRACTION(max_fps, 1), &SPA_FRACTION(1, 1), &SPA_FRACTION(max_fps, 1)));
}

// Starts receiving one of the ScreenCast streams, by its node id, at most max_fps images a second.
// Returns the stream's index, or -1.
EXPORT int sflw_screen_add_stream(struct screen *screen, uint32_t node_id, int max_fps)
{
    if (screen == NULL || screen->stream_count >= MAX_STREAMS || max_fps < 1)
        return -1;

    pw_thread_loop_lock(screen->loop);

    int index = screen->stream_count;
    struct stream *stream = &screen->streams[index];
    memset(stream, 0, sizeof(*stream));
    pthread_mutex_init(&stream->lock, NULL);
    stream->state = STATE_CONNECTING;
    stream->node_id = node_id;
    stream->loop = pw_thread_loop_get_loop(screen->loop);

    struct pw_properties *properties = pw_properties_new(
        PW_KEY_MEDIA_TYPE, "Video",
        PW_KEY_MEDIA_CATEGORY, "Capture",
        PW_KEY_MEDIA_ROLE, "Screen",
        NULL);
    stream->pw_stream = pw_stream_new(screen->core, "stepinflow-screen", properties);
    if (stream->pw_stream == NULL) {
        pthread_mutex_destroy(&stream->lock);
        pw_thread_loop_unlock(screen->loop);
        return -1;
    }
    pw_stream_add_listener(stream->pw_stream, &stream->listener, &stream_events, stream);

    uint8_t buffer[1024];
    struct spa_pod_builder builder = SPA_POD_BUILDER_INIT(buffer, sizeof(buffer));
    const struct spa_pod *params[1];
    params[0] = enum_format(&builder, max_fps);

    int result = pw_stream_connect(stream->pw_stream, PW_DIRECTION_INPUT, node_id,
        PW_STREAM_FLAG_AUTOCONNECT | PW_STREAM_FLAG_MAP_BUFFERS | PW_STREAM_FLAG_RT_PROCESS, params, 1);
    if (result < 0) {
        spa_hook_remove(&stream->listener);
        pw_stream_destroy(stream->pw_stream);
        pthread_mutex_destroy(&stream->lock);
        pw_thread_loop_unlock(screen->loop);
        return -1;
    }

    screen->stream_count++;
    pw_thread_loop_unlock(screen->loop);
    return index;
}

// STATE_FAILED with the reason in error, or how far the stream has got.
EXPORT int sflw_screen_state(struct screen *screen, int index, char *error, int error_size)
{
    if (screen == NULL || index < 0 || index >= screen->stream_count) {
        copy_text(error, error_size, "There is no such stream.");
        return STATE_FAILED;
    }

    pthread_mutex_lock(&screen->lock);
    bool screen_failed = screen->error[0] != '\0';
    if (screen_failed)
        copy_text(error, error_size, screen->error);
    pthread_mutex_unlock(&screen->lock);
    if (screen_failed)
        return STATE_FAILED;

    struct stream *stream = &screen->streams[index];
    pthread_mutex_lock(&stream->lock);
    int state = stream->state;
    if (state == STATE_FAILED)
        copy_text(error, error_size, stream->error);
    pthread_mutex_unlock(&stream->lock);
    return state;
}

// Pauses every stream, so the desktop stops copying images off the graphics card, or resumes them.
EXPORT void sflw_screen_set_active(struct screen *screen, int active)
{
    if (screen == NULL)
        return;

    pw_thread_loop_lock(screen->loop);
    for (int i = 0; i < screen->stream_count; i++)
        pw_stream_set_active(screen->streams[i].pw_stream, active != 0);
    pw_thread_loop_unlock(screen->loop);
}

// Asks every stream for at most max_fps images a second from now on: each offers its formats again,
// which agrees a new one in the same session, with no dialog. 0, or -1 where a stream refused.
EXPORT int sflw_screen_set_max_fps(struct screen *screen, int max_fps)
{
    if (screen == NULL || max_fps < 1)
        return -1;

    int result = 0;
    pw_thread_loop_lock(screen->loop);
    for (int i = 0; i < screen->stream_count; i++) {
        uint8_t buffer[1024];
        struct spa_pod_builder builder = SPA_POD_BUILDER_INIT(buffer, sizeof(buffer));
        const struct spa_pod *params[1];
        params[0] = enum_format(&builder, max_fps);
        if (pw_stream_update_params(screen->streams[i].pw_stream, params, 1) < 0)
            result = -1;
    }
    pw_thread_loop_unlock(screen->loop);
    return result;
}

// The newest image's size, and how many images have come so far: 0 means none yet.
EXPORT uint64_t sflw_screen_image(struct screen *screen, int index, int *width, int *height)
{
    *width = 0;
    *height = 0;
    if (screen == NULL || index < 0 || index >= screen->stream_count)
        return 0;

    struct stream *stream = &screen->streams[index];
    pthread_mutex_lock(&stream->lock);
    *width = stream->width;
    *height = stream->height;
    uint64_t sequence = stream->sequence;
    pthread_mutex_unlock(&stream->lock);
    return sequence;
}

// Copies a rectangle of the newest image, in the stream's pixels, as BGRA rows of width * 4 bytes.
// What falls outside the image is left as the caller had it. Returns the image's sequence number, or
// 0 when there is no image yet or destination is too small.
EXPORT uint64_t sflw_screen_copy(struct screen *screen, int index, int x, int y, int width, int height,
                                 uint8_t *destination, int64_t destination_size)
{
    if (screen == NULL || index < 0 || index >= screen->stream_count || destination == NULL)
        return 0;
    if (width <= 0 || height <= 0 || (int64_t)width * height * 4 > destination_size)
        return 0;

    struct stream *stream = &screen->streams[index];
    pthread_mutex_lock(&stream->lock);

    // The held buffer, or the copy made as the stream took it back.
    const uint8_t *pixels = stream->held_pixels;
    size_t stride = (size_t)stream->held_stride;
    if (stream->held == NULL) {
        pixels = stream->is_copied ? stream->pixels : NULL;
        stride = (size_t)stream->width * 4;
    }

    uint64_t sequence = stream->sequence;
    if (sequence == 0 || pixels == NULL) {
        pthread_mutex_unlock(&stream->lock);
        return 0;
    }

    bool swap = stream->video_format == SPA_VIDEO_FORMAT_RGBx || stream->video_format == SPA_VIDEO_FORMAT_RGBA;
    bool opaque = stream->video_format == SPA_VIDEO_FORMAT_BGRx || stream->video_format == SPA_VIDEO_FORMAT_RGBx;

    int from_x = x < 0 ? 0 : x;
    int from_y = y < 0 ? 0 : y;
    int to_x = x + width < stream->width ? x + width : stream->width;
    int to_y = y + height < stream->height ? y + height : stream->height;
    int count = to_x - from_x;

    for (int row = from_y; row < to_y && count > 0; row++) {
        const uint8_t *source = pixels + (size_t)row * stride + (size_t)from_x * 4;
        uint8_t *target = destination + ((size_t)(row - y) * (size_t)width + (size_t)(from_x - x)) * 4;

        if (!swap && !opaque) {
            memcpy(target, source, (size_t)count * 4);
            continue;
        }

        for (int i = 0; i < count; i++) {
            target[i * 4 + 0] = source[i * 4 + (swap ? 2 : 0)];
            target[i * 4 + 1] = source[i * 4 + 1];
            target[i * 4 + 2] = source[i * 4 + (swap ? 0 : 2)];
            target[i * 4 + 3] = opaque ? 255 : source[i * 4 + 3];
        }
    }

    pthread_mutex_unlock(&stream->lock);
    return sequence;
}

// Where the stream's cursor metadata last put the pointer, in the stream's pixels. 0 when the pointer
// is not over this stream or has not been seen yet.
EXPORT int sflw_screen_cursor(struct screen *screen, int index, int *x, int *y)
{
    *x = 0;
    *y = 0;
    if (screen == NULL || index < 0 || index >= screen->stream_count)
        return 0;

    struct stream *stream = &screen->streams[index];
    pthread_mutex_lock(&stream->lock);
    bool known = stream->cursor_known;
    *x = stream->cursor_x;
    *y = stream->cursor_y;
    pthread_mutex_unlock(&stream->lock);
    return known ? 1 : 0;
}

EXPORT void sflw_screen_close(struct screen *screen)
{
    if (screen == NULL)
        return;

    if (screen->loop != NULL) {
        pw_thread_loop_lock(screen->loop);
        for (int i = 0; i < screen->stream_count; i++) {
            spa_hook_remove(&screen->streams[i].listener);
            pw_stream_destroy(screen->streams[i].pw_stream);
            screen->streams[i].pw_stream = NULL;
        }
        if (screen->core != NULL) {
            spa_hook_remove(&screen->registry_listener);
            pw_proxy_destroy((struct pw_proxy *)screen->registry);
            spa_hook_remove(&screen->core_listener);
            pw_core_disconnect(screen->core);
        }
        pw_thread_loop_unlock(screen->loop);
        pw_thread_loop_stop(screen->loop);
    }
    if (screen->context != NULL)
        pw_context_destroy(screen->context);
    if (screen->loop != NULL)
        pw_thread_loop_destroy(screen->loop);

    for (int i = 0; i < screen->stream_count; i++) {
        free(screen->streams[i].pixels);
        pthread_mutex_destroy(&screen->streams[i].lock);
    }
    pthread_mutex_destroy(&screen->lock);
    free(screen);
}
