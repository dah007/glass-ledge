// Ports WidgetSize from src/GlassLedge.Core/Models/WidgetSize.cs

#[derive(Debug, Clone, Copy, PartialEq, Eq, serde::Serialize, serde::Deserialize, PartialEq, Eq)]
pub enum WidgetSize { Small, Medium, Large, ExtraLarge }

impl WidgetSize { pub fn grid(&self) -> (u8, u8) } // — (columns, rows): Small → (2, 2), Medium → (4, 2), Large → (4, 4), ExtraLarge → (5, 5)