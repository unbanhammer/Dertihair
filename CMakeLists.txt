cmake_minimum_required(VERSION 3.16)
project(dertihair VERSION 1.0.0 LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_AUTORCC ON)
include(GNUInstallDirs)

find_package(Qt6 REQUIRED COMPONENTS Widgets Network)
find_package(PkgConfig REQUIRED)
pkg_check_modules(XCB REQUIRED IMPORTED_TARGET xcb)
find_package(LayerShellQt CONFIG QUIET)

add_executable(dertihair
    src/main.cpp src/mainwindow.cpp src/widgets.cpp src/particles.cpp src/reticle.cpp
    src/overlay.cpp src/x11.cpp packaging/resources.qrc)
target_link_libraries(dertihair PRIVATE Qt6::Widgets Qt6::Network PkgConfig::XCB)

if(LayerShellQt_FOUND)
    message(STATUS "Wayland layer-shell overlay: enabled")
    target_compile_definitions(dertihair PRIVATE HAVE_LAYERSHELL)
    target_link_libraries(dertihair PRIVATE LayerShellQt::Interface)
else()
    message(WARNING "layer-shell-qt not found: building without the native Wayland overlay")
endif()

install(TARGETS dertihair RUNTIME DESTINATION ${CMAKE_INSTALL_BINDIR})
install(FILES packaging/dertihair.desktop DESTINATION ${CMAKE_INSTALL_DATADIR}/applications)
install(FILES packaging/dertihair.png DESTINATION ${CMAKE_INSTALL_DATADIR}/icons/hicolor/256x256/apps)
