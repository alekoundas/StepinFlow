// What both files of libstepinflow-screen use.
// Platform.Linux.csproj builds the library on Linux.

#pragma once

#include <stdio.h>

#define EXPORT __attribute__((visibility("default")))

static inline void copy_text(char *destination, int size, const char *text)
{
    if (destination != NULL && size > 0)
        snprintf(destination, (size_t)size, "%s", text != NULL ? text : "");
}
