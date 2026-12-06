cmake_minimum_required(VERSION 3.16)
project(luna_stm32_sil LANGUAGES C)

set(CMAKE_C_STANDARD 11)
set(CMAKE_C_STANDARD_REQUIRED ON)
set(CMAKE_C_EXTENSIONS OFF)

add_library(luna_fw_core STATIC
    src/luna_crc16.c
    src/luna_telemetry.c
    src/luna_sil.c
)
target_include_directories(luna_fw_core PUBLIC include)
if(UNIX)
    target_link_libraries(luna_fw_core PUBLIC m)
endif()

add_executable(luna_sil src/main_sil.c)
target_link_libraries(luna_sil PRIVATE luna_fw_core)

enable_testing()
add_executable(test_firmware tests/test_firmware.c)
target_link_libraries(test_firmware PRIVATE luna_fw_core)
add_test(NAME firmware_unit_tests COMMAND test_firmware)
