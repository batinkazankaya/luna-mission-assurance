CC ?= gcc
CFLAGS := -std=c11 -Wall -Wextra -Werror -Wpedantic -Wconversion -O2 -Iinclude
LDFLAGS := -lm

SRC_CORE := src/luna_crc16.c src/luna_telemetry.c src/luna_sil.c

.PHONY: all test sil check clean

all: luna_sil test_firmware

luna_sil: $(SRC_CORE) src/main_sil.c
	$(CC) $(CFLAGS) $(SRC_CORE) src/main_sil.c -o luna_sil $(LDFLAGS)

test_firmware: $(SRC_CORE) tests/test_firmware.c
	$(CC) $(CFLAGS) $(SRC_CORE) tests/test_firmware.c -o test_firmware $(LDFLAGS)

test: test_firmware
	./test_firmware

sil: luna_sil
	./luna_sil --scenario normal > ../samples/sil_normal_mission.csv
	./luna_sil --scenario combined > ../samples/sil_fault_mission.csv

check:
	cppcheck --enable=warning,performance,portability,style --std=c11 --suppress=missingIncludeSystem --suppress=checkersReport --suppress=unmatchedSuppression --inline-suppr --error-exitcode=1 -Iinclude src tests

clean:
	rm -f luna_sil test_firmware luna_sil.exe test_firmware.exe
