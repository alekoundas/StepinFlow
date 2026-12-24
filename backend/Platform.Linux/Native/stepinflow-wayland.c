// The monitors and the keymap as Wayland describes them.
// In C because Wayland's calls are mostly inline header code too.
// NativeWayland.cs calls it.

#include "stepinflow-common.h"

#include <stdbool.h>
#include <stdint.h>
#include <stdlib.h>
#include <string.h>
#include <sys/mman.h>
#include <unistd.h>

#include <wayland-client.h>
#include "xdg-output-unstable-v1-client-protocol.h"

#define MAX_OUTPUTS 16


// ================================================================
// The monitors
// ================================================================

struct output {
    struct wl_output *wl_output;
    uint32_t version;
    struct zxdg_output_v1 *xdg_output;

    char name[64];
    char description[256];
    int32_t geometry_x;
    int32_t geometry_y;
    bool has_logical;
    int32_t logical_x;
    int32_t logical_y;
    int32_t logical_width;
    int32_t logical_height;
    int32_t mode_width;
    int32_t mode_height;
    int32_t scale;
    int32_t transform;
};

struct outputs {
    struct zxdg_output_manager_v1 *manager;
    int count;
    struct output items[MAX_OUTPUTS];
};

static void on_output_geometry(void *data, struct wl_output *wl_output, int32_t x, int32_t y,
                               int32_t physical_width, int32_t physical_height, int32_t subpixel,
                               const char *make, const char *model, int32_t transform)
{
    struct output *output = data;
    (void)wl_output;
    (void)physical_width;
    (void)physical_height;
    (void)subpixel;
    (void)make;
    (void)model;

    output->geometry_x = x;
    output->geometry_y = y;
    output->transform = transform;
}

static void on_output_mode(void *data, struct wl_output *wl_output, uint32_t flags, int32_t width, int32_t height, int32_t refresh)
{
    struct output *output = data;
    (void)wl_output;
    (void)refresh;

    if (flags & WL_OUTPUT_MODE_CURRENT) {
        output->mode_width = width;
        output->mode_height = height;
    }
}

static void on_output_done(void *data, struct wl_output *wl_output)
{
    (void)data;
    (void)wl_output;
}

static void on_output_scale(void *data, struct wl_output *wl_output, int32_t factor)
{
    struct output *output = data;
    (void)wl_output;

    output->scale = factor;
}

static void on_output_name(void *data, struct wl_output *wl_output, const char *name)
{
    struct output *output = data;
    (void)wl_output;

    copy_text(output->name, sizeof(output->name), name);
}

static void on_output_description(void *data, struct wl_output *wl_output, const char *description)
{
    struct output *output = data;
    (void)wl_output;

    copy_text(output->description, sizeof(output->description), description);
}

static const struct wl_output_listener output_listener = {
    .geometry = on_output_geometry,
    .mode = on_output_mode,
    .done = on_output_done,
    .scale = on_output_scale,
    .name = on_output_name,
    .description = on_output_description,
};

static void on_xdg_logical_position(void *data, struct zxdg_output_v1 *xdg_output, int32_t x, int32_t y)
{
    struct output *output = data;
    (void)xdg_output;

    output->has_logical = true;
    output->logical_x = x;
    output->logical_y = y;
}

static void on_xdg_logical_size(void *data, struct zxdg_output_v1 *xdg_output, int32_t width, int32_t height)
{
    struct output *output = data;
    (void)xdg_output;

    output->has_logical = true;
    output->logical_width = width;
    output->logical_height = height;
}

static void on_xdg_done(void *data, struct zxdg_output_v1 *xdg_output)
{
    (void)data;
    (void)xdg_output;
}

// wl_output's own name and description, from its version 4, come first.
static void on_xdg_name(void *data, struct zxdg_output_v1 *xdg_output, const char *name)
{
    struct output *output = data;
    (void)xdg_output;

    if (output->name[0] == '\0')
        copy_text(output->name, sizeof(output->name), name);
}

static void on_xdg_description(void *data, struct zxdg_output_v1 *xdg_output, const char *description)
{
    struct output *output = data;
    (void)xdg_output;

    if (output->description[0] == '\0')
        copy_text(output->description, sizeof(output->description), description);
}

static const struct zxdg_output_v1_listener xdg_output_listener = {
    .logical_position = on_xdg_logical_position,
    .logical_size = on_xdg_logical_size,
    .done = on_xdg_done,
    .name = on_xdg_name,
    .description = on_xdg_description,
};

static void on_global(void *data, struct wl_registry *registry, uint32_t name, const char *interface, uint32_t version)
{
    struct outputs *outputs = data;

    if (strcmp(interface, wl_output_interface.name) == 0 && outputs->count < MAX_OUTPUTS) {
        struct output *output = &outputs->items[outputs->count++];
        output->version = version < 4 ? version : 4;
        output->scale = 1;
        output->wl_output = wl_registry_bind(registry, name, &wl_output_interface, output->version);
        wl_output_add_listener(output->wl_output, &output_listener, output);
    } else if (strcmp(interface, zxdg_output_manager_v1_interface.name) == 0) {
        outputs->manager = wl_registry_bind(registry, name, &zxdg_output_manager_v1_interface, version < 3 ? version : 3);
    }
}

static void on_global_remove(void *data, struct wl_registry *registry, uint32_t name)
{
    (void)data;
    (void)registry;
    (void)name;
}

static const struct wl_registry_listener registry_listener = {
    .global = on_global,
    .global_remove = on_global_remove,
};

// Asks the compositor for its monitors. NULL, with the reason in error, when there is no Wayland
// display; otherwise a list to read with sflw_outputs_get and free with sflw_outputs_free.
EXPORT struct outputs *sflw_outputs_read(char *error, int error_size)
{
    struct wl_display *display = wl_display_connect(NULL);
    if (display == NULL) {
        copy_text(error, error_size, "There is no Wayland display to ask for the monitors.");
        return NULL;
    }

    struct outputs *outputs = calloc(1, sizeof(*outputs));
    if (outputs == NULL) {
        wl_display_disconnect(display);
        copy_text(error, error_size, "Out of memory.");
        return NULL;
    }

    struct wl_registry *registry = wl_display_get_registry(display);
    wl_registry_add_listener(registry, &registry_listener, outputs);
    wl_display_roundtrip(display);

    if (outputs->manager != NULL) {
        for (int i = 0; i < outputs->count; i++) {
            struct output *output = &outputs->items[i];
            output->xdg_output = zxdg_output_manager_v1_get_xdg_output(outputs->manager, output->wl_output);
            zxdg_output_v1_add_listener(output->xdg_output, &xdg_output_listener, output);
        }
    }
    wl_display_roundtrip(display);
    wl_display_roundtrip(display);

    for (int i = 0; i < outputs->count; i++) {
        struct output *output = &outputs->items[i];

        // Without xdg-output: the compositor's place for it, and its mode turned and divided by its
        // whole-number scale.
        if (!output->has_logical) {
            bool turned = output->transform % 2 == 1;
            int32_t scale = output->scale > 0 ? output->scale : 1;
            output->logical_x = output->geometry_x;
            output->logical_y = output->geometry_y;
            output->logical_width = (turned ? output->mode_height : output->mode_width) / scale;
            output->logical_height = (turned ? output->mode_width : output->mode_height) / scale;
        }

        if (output->xdg_output != NULL)
            zxdg_output_v1_destroy(output->xdg_output);
        if (output->version >= 3)
            wl_output_release(output->wl_output);
        else
            wl_output_destroy(output->wl_output);
        output->xdg_output = NULL;
        output->wl_output = NULL;
    }

    if (outputs->manager != NULL)
        zxdg_output_manager_v1_destroy(outputs->manager);
    outputs->manager = NULL;
    wl_registry_destroy(registry);
    wl_display_disconnect(display);
    return outputs;
}

EXPORT int sflw_outputs_count(struct outputs *outputs)
{
    return outputs != NULL ? outputs->count : 0;
}

// One monitor: its connector name (DP-1), description, place and size in the compositor's logical
// space, current mode in pixels, whole-number scale and wl_output transform. 0 when there is none.
EXPORT int sflw_outputs_get(struct outputs *outputs, int index, char *name, int name_size,
                            char *description, int description_size,
                            int *logical_x, int *logical_y, int *logical_width, int *logical_height,
                            int *mode_width, int *mode_height, int *scale, int *transform)
{
    if (outputs == NULL || index < 0 || index >= outputs->count)
        return 0;

    struct output *output = &outputs->items[index];
    copy_text(name, name_size, output->name);
    copy_text(description, description_size, output->description);
    *logical_x = output->logical_x;
    *logical_y = output->logical_y;
    *logical_width = output->logical_width;
    *logical_height = output->logical_height;
    *mode_width = output->mode_width;
    *mode_height = output->mode_height;
    *scale = output->scale;
    *transform = output->transform;
    return 1;
}

EXPORT void sflw_outputs_free(struct outputs *outputs)
{
    free(outputs);
}


// ================================================================
// The keymap
// ================================================================

struct keymap {
    struct wl_seat *seat;
    uint32_t seat_version;
    uint32_t capabilities;
    char *text;
};

static void on_seat_capabilities(void *data, struct wl_seat *wl_seat, uint32_t capabilities)
{
    struct keymap *keymap = data;
    (void)wl_seat;

    keymap->capabilities = capabilities;
}

static void on_seat_name(void *data, struct wl_seat *wl_seat, const char *name)
{
    (void)data;
    (void)wl_seat;
    (void)name;
}

static const struct wl_seat_listener seat_listener = {
    .capabilities = on_seat_capabilities,
    .name = on_seat_name,
};

// From version 7 of the seat the file can only be mapped privately.
static void on_keyboard_keymap(void *data, struct wl_keyboard *wl_keyboard, uint32_t format, int32_t fd, uint32_t size)
{
    struct keymap *keymap = data;
    (void)wl_keyboard;

    if (format == WL_KEYBOARD_KEYMAP_FORMAT_XKB_V1 && keymap->text == NULL && size > 0) {
        char *mapped = mmap(NULL, size, PROT_READ, MAP_PRIVATE, fd, 0);
        if (mapped != MAP_FAILED) {
            keymap->text = strndup(mapped, size);
            munmap(mapped, size);
        }
    }

    close(fd);
}

static void on_keyboard_enter(void *data, struct wl_keyboard *wl_keyboard, uint32_t serial, struct wl_surface *surface, struct wl_array *keys)
{
    (void)data;
    (void)wl_keyboard;
    (void)serial;
    (void)surface;
    (void)keys;
}

static void on_keyboard_leave(void *data, struct wl_keyboard *wl_keyboard, uint32_t serial, struct wl_surface *surface)
{
    (void)data;
    (void)wl_keyboard;
    (void)serial;
    (void)surface;
}

static void on_keyboard_key(void *data, struct wl_keyboard *wl_keyboard, uint32_t serial, uint32_t time, uint32_t key, uint32_t state)
{
    (void)data;
    (void)wl_keyboard;
    (void)serial;
    (void)time;
    (void)key;
    (void)state;
}

static void on_keyboard_modifiers(void *data, struct wl_keyboard *wl_keyboard, uint32_t serial, uint32_t depressed,
                                  uint32_t latched, uint32_t locked, uint32_t group)
{
    (void)data;
    (void)wl_keyboard;
    (void)serial;
    (void)depressed;
    (void)latched;
    (void)locked;
    (void)group;
}

static void on_keyboard_repeat_info(void *data, struct wl_keyboard *wl_keyboard, int32_t rate, int32_t delay)
{
    (void)data;
    (void)wl_keyboard;
    (void)rate;
    (void)delay;
}

static const struct wl_keyboard_listener keyboard_listener = {
    .keymap = on_keyboard_keymap,
    .enter = on_keyboard_enter,
    .leave = on_keyboard_leave,
    .key = on_keyboard_key,
    .modifiers = on_keyboard_modifiers,
    .repeat_info = on_keyboard_repeat_info,
};

static void on_keymap_global(void *data, struct wl_registry *registry, uint32_t name, const char *interface, uint32_t version)
{
    struct keymap *keymap = data;

    if (strcmp(interface, wl_seat_interface.name) == 0 && keymap->seat == NULL) {
        keymap->seat_version = version < 7 ? version : 7;
        keymap->seat = wl_registry_bind(registry, name, &wl_seat_interface, keymap->seat_version);
        wl_seat_add_listener(keymap->seat, &seat_listener, keymap);
    }
}

static const struct wl_registry_listener keymap_registry_listener = {
    .global = on_keymap_global,
    .global_remove = on_global_remove,
};

// The compositor's keymap as XKB text, every layout the person switches between in it: GNOME and KDE
// give it to a keyboard as it is made, focused or not. NULL, with the reason in error, when there is
// none; otherwise text to free with sflw_keymap_free.
EXPORT char *sflw_keymap_read(char *error, int error_size)
{
    struct wl_display *display = wl_display_connect(NULL);
    if (display == NULL) {
        copy_text(error, error_size, "there is no Wayland display to read the keyboard layouts from.");
        return NULL;
    }

    struct keymap keymap = { 0 };
    struct wl_registry *registry = wl_display_get_registry(display);
    wl_registry_add_listener(registry, &keymap_registry_listener, &keymap);
    wl_display_roundtrip(display);
    wl_display_roundtrip(display);

    // Asking a seat that never had a keyboard for one is an error that ends the connection.
    struct wl_keyboard *keyboard = NULL;
    if (keymap.seat != NULL && (keymap.capabilities & WL_SEAT_CAPABILITY_KEYBOARD)) {
        keyboard = wl_seat_get_keyboard(keymap.seat);
        wl_keyboard_add_listener(keyboard, &keyboard_listener, &keymap);
        wl_display_roundtrip(display);
    }

    if (keyboard != NULL && keymap.seat_version >= 3)
        wl_keyboard_release(keyboard);
    else if (keyboard != NULL)
        wl_keyboard_destroy(keyboard);
    if (keymap.seat != NULL && keymap.seat_version >= 5)
        wl_seat_release(keymap.seat);
    else if (keymap.seat != NULL)
        wl_seat_destroy(keymap.seat);
    wl_registry_destroy(registry);
    wl_display_disconnect(display);

    if (keymap.text == NULL)
        copy_text(error, error_size, keyboard == NULL ? "the desktop has no keyboard to read the layouts from." : "the desktop gave no keymap.");
    return keymap.text;
}

EXPORT void sflw_keymap_free(char *keymap)
{
    free(keymap);
}
