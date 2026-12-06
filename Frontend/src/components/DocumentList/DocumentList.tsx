import React from "react";
import { IconButton, List, ListItem, ListItemButton, ListItemText, Typography } from "@mui/material";
import DeleteOutlineIcon from "@mui/icons-material/DeleteOutlined";
import { DocumentListProps } from "./DocumentListProps";

const DocumentList: React.FC<DocumentListProps> = ({
  documents,
  selectedDocument,
  onSelectDocument,
  onDeleteDocument,
}) => {
  if (!documents?.length) {
    return (
      <Typography variant="body2" color="text.secondary" sx={{ py: 1 }}>
        No documents yet. Upload a spreadsheet to get started.
      </Typography>
    );
  }

  return (
    <List
      sx={{
        width: "100%",
        bgcolor: "background.paper",
      }}
    >
      {documents.map((document) => (
        <ListItem
          disablePadding
          key={document.id}
          secondaryAction={
            onDeleteDocument && (
              <IconButton
                edge="end"
                aria-label={`Delete ${document.name}`}
                onClick={() => onDeleteDocument(document)}
              >
                <DeleteOutlineIcon />
              </IconButton>
            )
          }
        >
          <ListItemButton
            selected={selectedDocument?.id === document.id}
            onClick={() => onSelectDocument(document)}
          >
            <ListItemText
              primary={document.name}
              secondary={document.rowCount !== undefined ? `${document.rowCount} rows` : undefined}
            />
          </ListItemButton>
        </ListItem>
      ))}
    </List>
  );
};

export default DocumentList;
