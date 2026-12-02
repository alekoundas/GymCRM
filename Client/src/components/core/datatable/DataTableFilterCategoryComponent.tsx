import { ColumnFilterElementTemplateOptions } from "primereact/column";
import { MultiSelect, MultiSelectChangeEvent } from "primereact/multiselect";
import { CategoryDotComponent } from "../category/CategoryTagComponent";
import { NO_CATEGORY_COLOR } from "../../../services/CategoryColorService";
import { useTranslator } from "../../../services/TranslatorService";

// A category as a grid shows it, its colour already worked out.
export interface GridCategory {
  id: number;
  name: string;
  color: string;
}

// What the server reads as the groups in no category.
const NO_CATEGORY_VALUE = "null";

interface IOption {
  value: string;
  label: string;
  color: string;
}

interface IField {
  options: ColumnFilterElementTemplateOptions;
  categories: GridCategory[];
}

// A grid's category filter: any of the categories, each with its colour, and the groups
// in none. The page has the categories already and there are few, so unlike the id
// filter this one neither pages nor searches.
export default function DataTableFilterCategoryComponent({
  options,
  categories,
}: IField) {
  const { t } = useTranslator();

  const items: IOption[] = [
    ...categories.map((x) => ({
      value: x.id.toString(),
      label: x.name,
      color: x.color,
    })),
    { value: NO_CATEGORY_VALUE, label: t("No category"), color: NO_CATEGORY_COLOR },
  ];

  // The ids the grid holds, whether picked here or brought back from the url.
  const selected: string[] = Array.isArray(options.value) ? options.value : [];

  return (
    <MultiSelect
      value={selected}
      options={items}
      optionLabel="label"
      optionValue="value"
      itemTemplate={(item: IOption) => (
        <div className="flex align-items-center gap-2">
          <CategoryDotComponent color={item.color} />
          <span>{item.label}</span>
        </div>
      )}
      onChange={(e: MultiSelectChangeEvent) =>
        options.filterApplyCallback(e.value)
      }
      // Tall enough for a gym's few categories and "No category" without scrolling.
      scrollHeight="300px"
      placeholder="Any"
      className="p-column-filter"
      maxSelectedLabels={1}
      // Narrower than the id filter's 14rem, which makes room for faces: category
      // names are short, and the grid has a column more.
      style={{ minWidth: "10rem" }}
    />
  );
}
