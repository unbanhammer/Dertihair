// Catalog of ready-made reticles (ported 1:1 from MainForm.cs).
#pragma once
#include "reticle.h"

struct CatalogItem { const char *category; ReticlePreset preset; };

inline const QVector<CatalogItem> &catalog()
{
    static const QVector<CatalogItem> items = {
        {"Точки", {"Мини-точка", ReticleStyle::Dot, 4, 2, 0}},
        {"Точки", {"Точка", ReticleStyle::Dot, 6, 2, 0}},
        {"Точки", {"Крупная точка", ReticleStyle::Dot, 10, 3, 0}},
        {"Точки", {"Тонкая точка", ReticleStyle::Dot, 8, 1, 0}},
        {"Кольца", {"Малое кольцо", ReticleStyle::Ring, 10, 2, 0}},
        {"Кольца", {"Кольцо", ReticleStyle::Ring, 18, 2, 0}},
        {"Кольца", {"Толстое кольцо", ReticleStyle::Ring, 20, 4, 0}},
        {"Кольца", {"Тонкое кольцо", ReticleStyle::Ring, 22, 1, 0}},
        {"Кольца", {"Широкое кольцо", ReticleStyle::Ring, 26, 3, 0}},
        {"Кресты", {"Короткий крест", ReticleStyle::Cross, 8, 2, 3}},
        {"Кресты", {"Классический крест", ReticleStyle::Cross, 10, 2, 4}},
        {"Кресты", {"Длинный крест", ReticleStyle::Cross, 16, 2, 6}},
        {"Кресты", {"Тонкий крест", ReticleStyle::Cross, 14, 1, 5}},
        {"Кресты", {"Толстый крест", ReticleStyle::Cross, 14, 4, 5}},
        {"Кресты", {"Крест с точкой", ReticleStyle::CrossDot, 9, 2, 5}},
        {"Кресты", {"Точный крест", ReticleStyle::CrossDot, 14, 1, 7}},
        {"Кресты", {"Штрихи", ReticleStyle::Ticks, 12, 2, 4}},
        {"Кресты", {"Длинные штрихи", ReticleStyle::Ticks, 18, 2, 6}},
        {"Фигуры", {"Квадрат", ReticleStyle::Square, 14, 2, 0}},
        {"Фигуры", {"Большой квадрат", ReticleStyle::Square, 22, 3, 0}},
        {"Фигуры", {"Ромб", ReticleStyle::Diamond, 14, 2, 0}},
        {"Фигуры", {"Большой ромб", ReticleStyle::Diamond, 22, 3, 0}},
        {"Фигуры", {"Т-образный", ReticleStyle::TShape, 9, 2, 4}},
        {"Фигуры", {"Широкий Т", ReticleStyle::TShape, 14, 3, 6}},
        {"Комбинированные", {"Орбита", ReticleStyle::CircleCross, 16, 2, 0}},
        {"Комбинированные", {"Большая орбита", ReticleStyle::CircleCross, 24, 2, 0}},
        {"Комбинированные", {"Кольцо + точка", ReticleStyle::CrossDot, 18, 2, 0}},
        {"Комбинированные", {"Прицел FPS", ReticleStyle::CrossDot, 12, 2, 6}},
        {"Комбинированные", {"Снайперский", ReticleStyle::Cross, 24, 1, 12}},
        {"Комбинированные", {"Минимализм", ReticleStyle::Dot, 3, 1, 0}},
        {"Комбинированные", {"X-крест", ReticleStyle::XCross, 12, 2, 3}},
        {"Комбинированные", {"Большой X", ReticleStyle::XCross, 20, 2, 5}},
        {"Комбинированные", {"Тонкий X", ReticleStyle::XCross, 16, 1, 4}},
        {"Комбинированные", {"Y-прицел", ReticleStyle::YShape, 14, 2, 3}},
        {"Комбинированные", {"Большой Y", ReticleStyle::YShape, 22, 2, 5}},
        {"Точки", {"Точка 5", ReticleStyle::Dot, 5, 2, 0}},
        {"Точки", {"Точка 12", ReticleStyle::Dot, 12, 3, 0}},
        {"Кольца", {"Кольцо 14", ReticleStyle::Ring, 14, 2, 0}},
        {"Кольца", {"Кольцо 30", ReticleStyle::Ring, 30, 2, 0}},
        {"Кресты", {"Крест 12", ReticleStyle::Cross, 12, 2, 5}},
        {"Кресты", {"Крест 20", ReticleStyle::Cross, 20, 3, 7}},
        {"Кресты", {"Крест без разрыва", ReticleStyle::Cross, 14, 2, 0}},
        {"Фигуры", {"Квадрат 18", ReticleStyle::Square, 18, 2, 0}},
        {"Фигуры", {"Ромб 18", ReticleStyle::Diamond, 18, 2, 0}},
        {"Фигуры", {"Штрихи 20", ReticleStyle::Ticks, 20, 2, 5}},
        {"Комбинированные", {"X + точка", ReticleStyle::XCross, 14, 2, 4}},
    };
    return items;
}
